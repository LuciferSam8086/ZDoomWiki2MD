using System.Text;
using System.Text.RegularExpressions;

namespace ZDoomWiki2MD.Conversion.Wikitext;

/// <summary>Rewrites block-level HTML as the equivalent wikitext, so that a single parser handles both.</summary>
internal static partial class HtmlBlocks
{
    public static string ToWikitext(string text)
    {
        if (!text.Contains('<'))
        {
            return text;
        }

        text = HeadingRegex().Replace(text, match =>
        {
            string marks = new('=', match.Groups["level"].Value[0] - '0');
            return $"\n{marks} {match.Groups["title"].Value.ReplaceLineEndings(" ").Trim()} {marks}\n";
        });

        var result = new StringBuilder(text.Length);
        var lists = new Stack<char>();
        var divs = new Stack<bool>();
        int position = 0;
        foreach (Match match in BlockTagRegex().Matches(text))
        {
            result.Append(text, position, match.Index - position);
            position = match.Index + match.Length;
            bool closing = match.Groups["close"].Length > 0;
            string attributes = match.Groups["attributes"].Value.Trim().TrimEnd('/');
            switch (match.Groups["name"].Value.ToLowerInvariant())
            {
                case "div":
                    if (closing)
                    {
                        bool quote = divs.TryPop(out bool isQuote) && isQuote;
                        result.Append(quote ? $"\n{PageState.QuoteEnd}\n" : "");
                        if (!quote)
                        {
                            BreakLine(result, text, position);
                        }
                    }
                    else
                    {
                        bool quote = attributes.Contains("boilerplate", StringComparison.OrdinalIgnoreCase);
                        divs.Push(quote);
                        if (quote)
                        {
                            result.Append($"\n{PageState.QuoteStart}\n");
                        }
                        else
                        {
                            BreakLine(result, text, position);
                        }
                    }

                    break;
                case "p" or "center":
                    BreakLine(result, text, position);
                    break;
                case "blockquote":
                    result.Append('\n').Append(closing ? PageState.QuoteEnd : PageState.QuoteStart).Append('\n');
                    break;
                case "ul" or "ol":
                    if (closing)
                    {
                        lists.TryPop(out _);
                        StartLine(result);
                    }
                    else
                    {
                        lists.Push(match.Groups["name"].Value is "ol" or "OL" ? '#' : '*');
                    }

                    break;
                case "li":
                    StartLine(result);
                    if (!closing)
                    {
                        result.Append(lists.Count == 0 ? "*" : string.Concat(lists.Reverse())).Append(' ');
                        while (position < text.Length && char.IsWhiteSpace(text[position]))
                        {
                            position++;
                        }
                    }

                    break;
                case "table":
                    StartLine(result);
                    result.Append(closing ? "|}\n" : "{| " + attributes + "\n");
                    break;
                case "tr" when !closing:
                    StartLine(result);
                    result.Append("|- ").Append(attributes).Append('\n');
                    break;
                case "td" or "th" when !closing:
                    StartLine(result);
                    result.Append(match.Groups["name"].Value.ToLowerInvariant() == "th" ? '!' : '|');
                    if (attributes.Length > 0)
                    {
                        result.Append(' ').Append(attributes).Append(" |");
                    }

                    result.Append(' ');
                    break;
            }
        }

        return result.Append(text, position, text.Length - position).ToString();
    }

    private static void StartLine(StringBuilder result)
    {
        if (result.Length > 0 && result[^1] != '\n')
        {
            result.Append('\n');
        }
    }

    /// <summary>Starts a new paragraph if the tag is at the edge of its line, otherwise leaves the line whole.</summary>
    private static void BreakLine(StringBuilder result, string text, int position)
    {
        bool atStart = result.Length == 0 || result[^1] == '\n';
        bool atEnd = position >= text.Length || text[position] == '\n';
        if (!atStart)
        {
            // Inside a list item or a table cell a new line would end the item.
            int lineStart = result.Length;
            while (lineStart > 0 && result[lineStart - 1] != '\n')
            {
                lineStart--;
            }

            bool inItem = result[lineStart] is '*' or '#' or ':' or ';' or '|' or '!';
            result.Append(atEnd ? "\n" : inItem ? " " : "\n\n");
        }
    }

    [GeneratedRegex(@"<h(?<level>[1-6])(?:\s[^<>]*)?>(?<title>.*?)</h\k<level>\s*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex HeadingRegex();

    [GeneratedRegex(@"<(?<close>/?)(?<name>div|p|center|blockquote|ul|ol|li|table|tr|td|th)(?<attributes>(?:\s[^<>]*)?/?)>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BlockTagRegex();
}
