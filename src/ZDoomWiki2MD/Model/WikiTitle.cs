using System.Text;

namespace ZDoomWiki2MD.Model;

/// <summary>Title rules of the wiki ("first-letter" case mode).</summary>
public static class WikiTitle
{
    private static readonly string[] s_namespaces =
    [
        "Media", "Special", "Talk", "User", "User talk", "ZDoom", "ZDoom talk", "File", "File talk",
        "MediaWiki", "MediaWiki talk", "Template", "Template talk", "Help", "Help talk",
        "Category", "Category talk", "Raze", "Raze talk",
    ];

    /// <summary>
    /// Canonical form, to be used as an ordinal dictionary key: <c>_</c> becomes a space, spaces are
    /// collapsed and trimmed, a leading <c>:</c> is dropped, the first letter is upper case (also after a
    /// known namespace, whose name is canonicalized). Fragments must be removed by the caller.
    /// </summary>
    public static string Normalize(string title)
    {
        ArgumentNullException.ThrowIfNull(title);

        string text = CollapseSpaces(title);
        if (text.StartsWith(':'))
        {
            text = text[1..].TrimStart();
        }

        int colon = text.IndexOf(':');
        if (colon > 0)
        {
            string prefix = text[..colon].TrimEnd();
            if (string.Equals(prefix, "Image", StringComparison.OrdinalIgnoreCase))
            {
                prefix = "File";
            }

            foreach (string ns in s_namespaces)
            {
                if (string.Equals(prefix, ns, StringComparison.OrdinalIgnoreCase))
                {
                    return ns + ":" + UpperFirst(text[(colon + 1)..].TrimStart());
                }
            }
        }

        return UpperFirst(text);
    }

    private static string UpperFirst(string text) =>
        text.Length == 0 || char.IsUpper(text[0]) ? text : char.ToUpperInvariant(text[0]) + text[1..];

    private static string CollapseSpaces(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (char raw in text)
        {
            char c = raw is '_' or '\u00A0' || char.IsWhiteSpace(raw) ? ' ' : raw;
            if (c != ' ' || (result.Length > 0 && result[^1] != ' '))
            {
                result.Append(c);
            }
        }

        if (result.Length > 0 && result[^1] == ' ')
        {
            result.Length--;
        }

        return result.ToString();
    }
}
