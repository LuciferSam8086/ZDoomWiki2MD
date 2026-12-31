using System.Globalization;
using System.Text;

namespace ZDoomWiki2MD.Conversion;

/// <summary>Heading fragments with the rules of GitHub, repeated headings included.</summary>
internal sealed class Slugger
{
    private readonly HashSet<string> _used = new(StringComparer.Ordinal);

    public string Next(string heading)
    {
        string slug = Slug(heading);
        string candidate = slug;
        for (int i = 1; !_used.Add(candidate); i++)
        {
            candidate = slug + "-" + i.ToString(CultureInfo.InvariantCulture);
        }

        return candidate;
    }

    private static string Slug(string heading)
    {
        var result = new StringBuilder(heading.Length);
        foreach (char c in heading.Trim().ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(c) || c is '_' or '-')
            {
                result.Append(c);
            }
            else if (c == ' ')
            {
                result.Append('-');
            }
        }

        return result.ToString();
    }
}
