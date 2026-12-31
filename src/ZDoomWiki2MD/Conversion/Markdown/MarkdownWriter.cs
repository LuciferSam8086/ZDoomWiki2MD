using System.Text;
using System.Text.RegularExpressions;
using ZDoomWiki2MD.Conversion.Wikitext;

namespace ZDoomWiki2MD.Conversion.Markdown;

/// <summary>Writes blocks as Markdown. One instance per page, because only the first link to a destination is kept.</summary>
internal sealed partial class MarkdownWriter(string path, ILinkResolver links, IReadOnlySet<string> parameterNames)
{
    private readonly HashSet<string> _linked = new(StringComparer.Ordinal);

    /// <summary>Blocks separated by one blank line, without a final newline.</summary>
    public string Blocks(IEnumerable<Block> blocks) =>
        string.Join("\n\n", blocks.Select(Block).Where(text => text.Length > 0));

    private string Block(Block block) => block switch
    {
        HeadingBlock heading => new string('#', heading.Level) + " " + EscapeText(SignatureFinder.Collapse(InlineText.Plain(heading.Content))),
        ParagraphBlock paragraph => EscapeLineStart(Inlines(paragraph.Content)),
        CodeBlock code => Fence(code),
        QuoteBlock quote => Quote(quote),
        ListBlock list => List(list),
        TableBlock table => TableWriter.Write(table, this),
        _ => throw new InvalidOperationException("Unknown block."),
    };

    private string Quote(QuoteBlock quote)
    {
        string text = Blocks(quote.Content);
        return text.Length == 0 ? "" : string.Join('\n', text.Split('\n').Select(line => line.Length == 0 ? ">" : "> " + line));
    }

    private static string Fence(CodeBlock code)
    {
        int longest = BackticksRegex().Matches(code.Code).Select(match => match.Length).DefaultIfEmpty().Max();
        string fence = new('`', Math.Max(3, longest + 1));
        return $"{fence}{code.Language}\n{code.Code}\n{fence}";
    }

    private string List(ListBlock list)
    {
        var result = new StringBuilder();
        int number = 0;
        foreach (ListItem item in list.Items)
        {
            number = item.Ordered ? number + 1 : 0;
            string marker = item.Ordered ? $"{number}. " : "- ";
            string text = Item(item);
            if (text.Length == 0)
            {
                continue;
            }

            if (result.Length > 0)
            {
                result.Append('\n');
            }

            string indent = new(' ', marker.Length);
            result.Append(marker).Append(string.Join('\n', text.Split('\n').Select((line, i) => i == 0 || line.Length == 0 ? line : indent + line)));
        }

        return result.ToString();
    }

    /// <summary>Text of an item on a single line, followed by nested blocks without blank lines.</summary>
    private string Item(ListItem item)
    {
        var result = new StringBuilder();
        bool afterText = false;
        foreach (Block block in item.Content)
        {
            string text = Block(block);
            if (text.Length == 0)
            {
                continue;
            }

            // "''tid'': meaning" is a parameter also where the signature uses another name.
            if (result.Length == 0)
            {
                text = TermRegex().Replace(text, "`$2`");
            }

            if (result.Length > 0)
            {
                result.Append(!afterText || block is not ParagraphBlock ? "\n" : result[^1] is '.' or ':' or ',' or ';' or '!' or '?' ? " " : "; ");
            }

            // "`FLAG` — meaning" is written in many ways: always use a colon, as for parameters.
            result.Append(result.Length == 0 ? TermDashRegex().Replace(text, "$1: ") : text);
            afterText = block is ParagraphBlock;
        }

        return result.ToString();
    }

    /// <summary>Text on one line.</summary>
    public string Inlines(IReadOnlyList<Inline> content)
    {
        var result = new StringBuilder();
        foreach (Inline inline in MergeCode(content))
        {
            string text = Inline(inline);

            // Two adjacent pieces must not form a link by chance.
            if (text.StartsWith('(') && inline is not TextInline { Text: "" } && result.Length > 0 && result[^1] == ']')
            {
                result.Insert(result.Length - 1, '\\');
            }

            // Adjacent code spans would merge their marks.
            if (result.Length > 1 && result[^1] == '`' && result[^2] != '`' && text.Length > 1 && text[0] == '`' && text[1] != '`')
            {
                result.Length--;
                text = text[1..];
            }

            result.Append(text);
        }

        return SpacesRegex().Replace(result.ToString(), " ").Trim();
    }

    private string Inline(Inline inline) => inline switch
    {
        TextInline text => EscapeText(text.Text),
        CodeInline code => Code(code),
        StrongInline strong => Emphasis("**", strong.Content),
        EmphasisInline emphasis => Emphasis("*", emphasis.Content),
        StrikeInline strike => Emphasis("~~", strike.Content),
        LinkInline link => Link(link),
        ExternalLinkInline link => ExternalLink(link),
        ImageInline { Caption.Count: > 0 } image => "Image: " + Inlines(image.Caption),
        LineBreakInline => " ",
        CodeBlockInline block => CodeSpan(block.Block.Code),
        _ => "",
    };

    /// <summary>Joins code that the wiki had to split, as in <c>{{c|a}}={{c|b}}</c>.</summary>
    private static List<Inline> MergeCode(IReadOnlyList<Inline> content)
    {
        var result = new List<Inline>(content.Count);
        foreach (Inline inline in content)
        {
            if (inline is CodeInline code)
            {
                if (result is [.., CodeInline before])
                {
                    result[^1] = new CodeInline([.. before.Content, .. code.Content]);
                    continue;
                }

                if (result is [.., CodeInline first, TextInline { Text: "=" or "|" or "." or "_" or "::" or "->" } glue])
                {
                    result.RemoveAt(result.Count - 1);
                    result[^1] = new CodeInline([.. first.Content, glue, .. code.Content]);
                    continue;
                }
            }

            result.Add(inline);
        }

        return result;
    }

    private string Emphasis(string marks, IReadOnlyList<Inline> content)
    {
        string plain = InlineText.Plain(content);
        string trimmed = plain.Trim();
        Inline[] visible = [.. content.Where(i => i is not (AnchorInline or TextInline { Text: "" }))];
        if (trimmed.Length == 0)
        {
            return plain.Length == 0 ? "" : " ";
        }

        string before = char.IsWhiteSpace(plain[0]) ? " " : "";
        string after = char.IsWhiteSpace(plain[^1]) ? " " : "";
        bool hasLink = InlineText.Descendants(content).Any(i => i is LinkInline or ExternalLinkInline);
        bool hasCode = InlineText.Descendants(content).Any(i => i is CodeInline);
        if (!hasLink && trimmed.EndsWith(':') && IsIdentifier(trimmed[..^1]))
        {
            return before + CodeSpan(trimmed[..^1]) + ":" + after;
        }

        if (!hasLink && ((hasCode && !trimmed.Contains(' ')) || IsIdentifier(trimmed)))
        {
            return before + CodeSpan(trimmed) + after;
        }

        string text = Inlines(content);

        // Emphasis adds nothing to a link or to code.
        if (text.Length == 0 || visible is [LinkInline or CodeInline])
        {
            return before + text + after;
        }

        return $"{before}{marks}{text}{marks}{after}";
    }

    private bool IsIdentifier(string text) => parameterNames.Contains(text) || IdentifierRegex().IsMatch(text);

    private string Code(CodeInline code)
    {
        string text = InlineText.Plain(code.Content);
        LinkInline[] targets = [.. InlineText.Descendants(code.Content).OfType<LinkInline>()];
        if (targets.Length > 1)
        {
            // Of a prototype with linked types, the function is the useful destination.
            targets = [.. targets.Where(link => text.Contains(InlineText.Plain(link.Content) + "(", StringComparison.Ordinal)).Take(1)];
        }

        if (targets is [var only])
        {
            // A link cannot be a part of a code span, so it covers all of it.
            return LinkTo(only.Target, CodeSpan(text));
        }

        return InlineText.Descendants(code.Content).OfType<ExternalLinkInline>().ToArray() is [{ Content.Count: > 0 } external]
            ? ExternalLinkTo(external.Url, CodeSpan(text))
            : CodeSpan(text);
    }

    private static string CodeSpan(string text)
    {
        string code = SpacesRegex().Replace(text, " ");
        string trimmed = code.Trim();
        if (trimmed.Length == 0)
        {
            return code.Length == 0 ? "" : " ";
        }

        int longest = BackticksRegex().Matches(trimmed).Select(match => match.Length).DefaultIfEmpty().Max();
        string marks = new('`', longest + 1);
        string padding = longest > 0 ? " " : "";
        return $"{(code[0] == ' ' ? " " : "")}{marks}{padding}{trimmed}{padding}{marks}{(code[^1] == ' ' ? " " : "")}";
    }

    private string Link(LinkInline link)
    {
        string plain = InlineText.Plain(link.Content).Trim();
        ResolvedLink? resolved = links.Resolve(link.Target);
        bool isCode = IdentifierRegex().IsMatch(plain) && plain.Contains('_')
            || (resolved is { IsCode: true } && IsNameOf(plain, link.Target));
        string text = isCode ? CodeSpan(plain) : Inlines(link.Content);
        return LinkTo(link.Target, text);
    }

    /// <summary>The text is the identifier that the destination documents, not a phrase about it.</summary>
    private static bool IsNameOf(string text, LinkTarget target)
    {
        if (!NameRegex().IsMatch(text))
        {
            return false;
        }

        string name = target.Fragment ?? target.Title[(target.Title.LastIndexOfAny([':', '/']) + 1)..];
        return Key(text.EndsWith("()", StringComparison.Ordinal) ? text[..^2] : text) == Key(name);

        static string Key(string value) => value.Replace('_', ' ').Trim();
    }

    private string LinkTo(LinkTarget target, string text)
    {
        if (text.Trim().Length == 0 || links.Resolve(target) is not { } resolved)
        {
            return text;
        }

        bool samePage = resolved.Path == path;
        if ((samePage && resolved.Fragment is null) || !_linked.Add(resolved.Path + "#" + resolved.Fragment))
        {
            return text;
        }

        string address = samePage ? "" : RelativePath(path, resolved.Path);
        return Bracket(text, EscapeUrl(address) + (resolved.Fragment is null ? "" : "#" + EscapeUrl(resolved.Fragment)));
    }

    private string ExternalLink(ExternalLinkInline link)
    {
        string text = Inlines(link.Content);
        return text.Length == 0 ? link.Url : ExternalLinkTo(link.Url, text);
    }

    private string ExternalLinkTo(string url, string text) => _linked.Add(url) ? Bracket(text, EscapeUrl(url)) : text;

    private static string Bracket(string text, string url)
    {
        string trimmed = text.Trim();
        string before = text.StartsWith(' ') ? " " : "";
        string after = text.EndsWith(' ') ? " " : "";

        // Links cannot be nested.
        trimmed = NestedLinkRegex().Replace(trimmed, "$1");
        return $"{before}[{trimmed}]({url}){after}";
    }

    internal static string RelativePath(string from, string to)
    {
        string[] source = from.Split('/');
        string[] target = to.Split('/');
        int common = 0;
        while (common < source.Length - 1 && common < target.Length - 1 && source[common] == target[common])
        {
            common++;
        }

        return string.Concat(Enumerable.Repeat("../", source.Length - 1 - common)) + string.Join('/', target.Skip(common));
    }

    private static string EscapeUrl(string url) => url
        .Replace(" ", "%20")
        .Replace("(", "%28")
        .Replace(")", "%29")
        .Replace("<", "%3C")
        .Replace(">", "%3E");

    /// <summary>
    /// Escapes only what Markdown would interpret. Underscores inside words are safe and stay as they are,
    /// so that names can be found with grep.
    /// </summary>
    internal static string EscapeText(string text)
    {
        var result = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            char next = i + 1 < text.Length ? text[i + 1] : ' ';
            char previous = i > 0 ? text[i - 1] : ' ';
            bool escape = c switch
            {
                '`' => true,
                '\\' => char.IsAsciiLetterOrDigit(next) is false && next is not ' ',
                '*' => !(char.IsWhiteSpace(previous) && char.IsWhiteSpace(next)),
                '<' => char.IsAsciiLetter(next) || next is '/' or '!' or '?' || i + 1 == text.Length,
                '&' => EntityRegex().IsMatch(text, i),
                ']' => next == '(',
                '~' => next == '~',
                _ => false,
            };
            if (escape)
            {
                result.Append('\\');
            }

            result.Append(char.IsWhiteSpace(c) ? ' ' : c is '\u200E' or '\u200F' or '\u200B' or '\uFEFF' ? "" : c);
        }

        return result.ToString();
    }

    private static string EscapeLineStart(string text) =>
        LineStartRegex().Match(text) is { Success: true } match
            ? text[..(match.Length - 1)] + "\\" + text[(match.Length - 1)..]
            : text;

    [GeneratedRegex("`+", RegexOptions.CultureInvariant)]
    private static partial Regex BackticksRegex();

    [GeneratedRegex(@"[\s\u00A0]+", RegexOptions.CultureInvariant)]
    private static partial Regex SpacesRegex();

    [GeneratedRegex(@"\G&(?:#\d+|#x[0-9a-f]+|[a-z][a-z0-9]*);", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EntityRegex();

    [GeneratedRegex(@"^[$+-]?(?=\w*(?:_|[a-z][A-Z]))[A-Za-z_]\w*(?:\.\w+)*(?:\(\))?$", RegexOptions.CultureInvariant)]
    private static partial Regex IdentifierRegex();

    [GeneratedRegex(@"^[$+-]?[A-Za-z_][\w.]*(?:\(\))?$", RegexOptions.CultureInvariant)]
    private static partial Regex NameRegex();

    [GeneratedRegex(@"^(?:#{1,6}(?=\s)|\+(?=\s)|\d+[.)](?=\s)|>|={3,}|-{3,}|\|)", RegexOptions.CultureInvariant)]
    private static partial Regex LineStartRegex();

    [GeneratedRegex(@"^(\*{1,2})([a-z]\w*)\1(?=\s*:)", RegexOptions.CultureInvariant)]
    private static partial Regex TermRegex();

    [GeneratedRegex(@"^(`[^`]+`|\[`[^`]+`\]\([^()\s]*\))\s*(?:—|–|--?|:)\s+(?=\S)", RegexOptions.CultureInvariant)]
    private static partial Regex TermDashRegex();

    [GeneratedRegex(@"\[([^\[\]]*)\]\([^()\s]*\)", RegexOptions.CultureInvariant)]
    private static partial Regex NestedLinkRegex();
}
