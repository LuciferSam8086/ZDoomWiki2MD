using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace ZDoomWiki2MD.Conversion.Wikitext;

internal static partial class LiteralTags
{
    /// <summary>Stores the content of a literal tag and returns the text that represents it.</summary>
    public static string ToMarker(PreLiteralTag tag, PageState state)
    {
        switch (tag.Name)
        {
            case "nowiki":
                // Often empty, only to break up syntax; still a boundary for the inline parser.
                return state.AddLiteral(new LiteralText(WebUtility.HtmlDecode(tag.Content)));
            case "pre":
                string content = NowikiRegex().Replace(tag.Content, "");
                return state.AddLiteral(new LiteralCode(null, TrimBlock(WebUtility.HtmlDecode(content)), Inline: false));
            case "syntaxhighlight":
            case "source":
                // <source.wad> and <source file> are syntax placeholders, not tags, but never have a closing tag.
                string? language = LanguageRegex().Match(tag.Attributes) is { Success: true } match ? match.Groups[1].Value.ToLowerInvariant() : null;
                bool inline = tag.Attributes.Contains("inline", StringComparison.OrdinalIgnoreCase)
                    || tag.Attributes.Contains("enclose=\"none\"", StringComparison.OrdinalIgnoreCase);
                return state.AddLiteral(new LiteralCode(language, TrimBlock(tag.Content), inline));
            case "gallery":
                return Gallery(tag.Content);
            case "math":
                return state.AddLiteral(new LiteralCode(null, tag.Content.Trim(), Inline: true));
            default:
                return "";
        }
    }

    private static string Gallery(string content)
    {
        var list = new StringBuilder("\n");
        foreach (string line in content.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            int pipe = line.IndexOf('|');
            string caption = pipe < 0 ? "" : line[(pipe + 1)..].Trim();
            if (caption.Length > 0)
            {
                list.Append("* Image: ").Append(caption).Append('\n');
            }
        }

        return list.ToString();
    }

    private static string TrimBlock(string code)
    {
        string text = code.Replace("\r", "").TrimEnd();
        int start = 0;
        for (int i = 0; i < text.Length && char.IsWhiteSpace(text[i]); i++)
        {
            if (text[i] == '\n')
            {
                start = i + 1;
            }
        }

        return text[start..];
    }

    [GeneratedRegex(@"</?nowiki\s*/?>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NowikiRegex();

    [GeneratedRegex(@"\blang(?:uage)?\s*=\s*[""']?([\w+#-]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LanguageRegex();
}
