using System.Text;
using System.Text.RegularExpressions;

namespace ZDoomWiki2MD.Conversion.Wikitext;

/// <summary>Parses expanded wikitext into blocks.</summary>
internal sealed partial class BlockParser(PageState state)
{
    private readonly InlineParser _inlines = new(state);

    public IReadOnlyList<Block> Parse(string text) => ParseLines(HtmlBlocks.ToWikitext(RemoveInvisible(text)).Split('\n'));

    /// <summary>Drops switches such as <c>__NOTOC__</c>, and category links with their line when alone on it.</summary>
    private string RemoveInvisible(string text)
    {
        text = SwitchRegex().Replace(text.Replace("\r", ""), "");
        return CategoryRegex().Replace(text, match =>
        {
            _inlines.Parse(match.Value.Trim());
            bool wholeLine = (match.Index == 0 || text[match.Index - 1] == '\n') && match.Value.EndsWith('\n');
            return match.Value.EndsWith('\n') && !wholeLine ? "\n" : "";
        });
    }

    private List<Block> ParseLines(IReadOnlyList<string> lines)
    {
        var blocks = new List<Block>();
        var paragraph = new List<string>();
        int i = 0;

        void EndParagraph()
        {
            if (paragraph.Count > 0)
            {
                AddParagraph(blocks, Join(paragraph));
                paragraph.Clear();
            }
        }

        while (i < lines.Count)
        {
            string line = lines[i];
            string trimmed = line.Trim();
            if (trimmed.Length == 0)
            {
                EndParagraph();
                i++;
            }
            else if (trimmed[0] == PageState.QuoteStart)
            {
                EndParagraph();
                int end = FindEnd(lines, i, l => l.StartsWith(PageState.QuoteStart), l => l.StartsWith(PageState.QuoteEnd));
                List<Block> content = ParseLines([.. lines.Skip(i + 1).Take(end - i - 1)]);
                if (content.Count > 0)
                {
                    blocks.Add(new QuoteBlock(content));
                }

                i = end + 1;
            }
            else if (trimmed[0] == PageState.QuoteEnd)
            {
                i++;
            }
            else if (TableStartRegex().IsMatch(line))
            {
                EndParagraph();
                int end = FindEnd(lines, i, l => TableStartRegex().IsMatch(l), l => l.StartsWith("|}", StringComparison.Ordinal));
                string first = trimmed.TrimStart(':').TrimStart();
                blocks.AddRange(TableParser.Parse([first, .. lines.Skip(i + 1).Take(end - i - 1)], ParseCell, _inlines.Parse));

                // Text after the end of the table belongs to a new line.
                string rest = end < lines.Count ? lines[end].Trim()[2..] : "";
                i = end + 1;
                if (rest.Trim().Length > 0)
                {
                    paragraph.Add(rest);
                }
            }
            else if (HeadingRegex().Match(trimmed) is { Success: true } heading && line[0] == '=')
            {
                EndParagraph();
                string marks = heading.Groups["open"].Value;
                int level = Math.Min(marks.Length, heading.Groups["close"].Length);
                string title = new string('=', marks.Length - level) + heading.Groups["title"].Value + new string('=', heading.Groups["close"].Length - level);
                blocks.Add(new HeadingBlock(level, _inlines.Parse(title.Trim())));
                i++;
            }
            else if (line[0] is '*' or '#' or ':' or ';')
            {
                EndParagraph();
                i = ReadList(lines, i, blocks);
            }
            else if (line[0] == ' ')
            {
                EndParagraph();
                i = ReadIndentedCode(lines, i, blocks);
            }
            else if (RuleRegex().IsMatch(line))
            {
                EndParagraph();
                i++;
            }
            else
            {
                paragraph.Add(line);
                i++;
            }
        }

        EndParagraph();
        return blocks;
    }

    private IReadOnlyList<Block> ParseCell(string text) => ParseLines(text.Split('\n'));

    private static int FindEnd(IReadOnlyList<string> lines, int start, Predicate<string> opens, Predicate<string> closes)
    {
        int depth = 0;
        for (int i = start; i < lines.Count; i++)
        {
            string line = lines[i].TrimStart();
            if (opens(line))
            {
                depth++;
            }
            else if (closes(line) && --depth == 0)
            {
                return i;
            }
        }

        return lines.Count;
    }

    /// <summary>Quotes are balanced line by line in MediaWiki, so each line is closed before joining.</summary>
    private List<Inline> Join(IReadOnlyList<string> lines)
    {
        var result = new List<Inline>();
        foreach (string line in lines)
        {
            if (result.Count > 0 && result[^1] is not LineBreakInline)
            {
                result.Add(new TextInline(" "));
            }

            result.AddRange(_inlines.Parse(line.Trim()));
        }

        return result;
    }

    /// <summary>Adds one paragraph per line break, moving code blocks out of the text.</summary>
    private static void AddParagraph(List<Block> blocks, IReadOnlyList<Inline> content)
    {
        var current = new List<Inline>();
        void End()
        {
            if (current.Exists(inline => inline is AnchorInline or ImageInline) || InlineText.Plain(current).Trim().Length > 0)
            {
                blocks.Add(new ParagraphBlock([.. current]));
            }

            current.Clear();
        }

        Inline[] pieces = [.. LiftBreaks(content)];
        for (int i = 0; i < pieces.Length; i++)
        {
            Inline inline = pieces[i];
            switch (inline)
            {
                case LineBreakInline when IsWrap(InlineText.Plain(current), InlineText.Plain(pieces.Skip(i + 1).TakeWhile(p => p is not LineBreakInline))):
                    current.Add(new TextInline(" "));
                    break;
                case LineBreakInline:
                    End();
                    break;
                case ImageInline { Caption.Count: > 0 }:
                    End();
                    current.Add(inline);
                    End();
                    break;
                case CodeBlockInline code:
                    End();
                    blocks.Add(code.Block);
                    break;
                default:
                    current.Add(inline);
                    break;
            }
        }

        End();
    }

    /// <summary>The break only wraps a sentence to fit the page.</summary>
    private static bool IsWrap(string before, string after)
    {
        string left = before.TrimEnd();
        string right = after.TrimStart();
        return left.Length > 0 && right.Length > 0
            && (char.IsLetter(left[^1]) || left[^1] == ',')
            && char.IsLower(right[0])
            && left.Count(c => c == ' ') >= 2;
    }

    /// <summary>Splits emphasis that spans a line break, so that breaks are only at the top level.</summary>
    internal static IEnumerable<Inline> LiftBreaks(IEnumerable<Inline> content)
    {
        foreach (Inline inline in content)
        {
            Func<IReadOnlyList<Inline>, Inline>? wrap = inline switch
            {
                StrongInline => part => new StrongInline(part),
                EmphasisInline => part => new EmphasisInline(part),
                StrikeInline => part => new StrikeInline(part),
                CodeInline => part => new CodeInline(part),
                _ => null,
            };
            if (wrap is null || !InlineText.Descendants([inline]).Any(i => i is LineBreakInline or CodeBlockInline))
            {
                yield return inline;
                continue;
            }

            IReadOnlyList<Inline> children = inline switch
            {
                StrongInline strong => strong.Content,
                EmphasisInline emphasis => emphasis.Content,
                StrikeInline strike => strike.Content,
                _ => ((CodeInline)inline).Content,
            };
            var part = new List<Inline>();
            foreach (Inline child in LiftBreaks(children))
            {
                if (child is LineBreakInline or CodeBlockInline)
                {
                    if (part.Count > 0)
                    {
                        yield return wrap([.. part]);
                        part.Clear();
                    }

                    yield return child;
                }
                else
                {
                    part.Add(child);
                }
            }

            if (part.Count > 0)
            {
                yield return wrap([.. part]);
            }
        }
    }

    private int ReadIndentedCode(IReadOnlyList<string> lines, int start, List<Block> blocks)
    {
        int end = start;
        while (end < lines.Count && lines[end].StartsWith(' '))
        {
            end++;
        }

        // A wrapped highlighted block is not indented code.
        if (end == start + 1 && MarkerOnlyRegex().IsMatch(lines[start]))
        {
            AddParagraph(blocks, _inlines.Parse(lines[start].Trim()));
            return end;
        }

        // A sentence typed after a stray space.
        if (end == start + 1 && ProseRegex().IsMatch(lines[start]))
        {
            AddParagraph(blocks, _inlines.Parse(lines[start].Trim()));
            return end;
        }

        var code = new StringBuilder();
        for (int i = start; i < end; i++)
        {
            code.Append(CodeText(lines[i][1..])).Append('\n');
        }

        string text = code.ToString().TrimEnd();
        string body = string.Join('\n', text.Split('\n').SkipWhile(string.IsNullOrWhiteSpace).Select(l => l.TrimEnd()));
        if (body.Length > 0)
        {
            blocks.Add(new CodeBlock(null, body));
        }

        return end;
    }

    private string CodeText(string line) => InlineText.Plain(_inlines.Parse(line)).Replace('\u00A0', ' ');

    private int ReadList(IReadOnlyList<string> lines, int start, List<Block> blocks)
    {
        var builder = new ListBuilder();
        int i = start;
        while (i < lines.Count)
        {
            string line = lines[i];
            bool afterBlank = false;
            if (string.IsNullOrWhiteSpace(line))
            {
                int next = i;
                while (next < lines.Count && string.IsNullOrWhiteSpace(lines[next]))
                {
                    next++;
                }

                if (next == lines.Count || lines[next][0] is not ('*' or '#' or ':' or ';') || TableStartRegex().IsMatch(lines[next]))
                {
                    break;
                }

                i = next;
                line = lines[i];
                afterBlank = true;
            }

            Match match = ListLineRegex().Match(line);
            if (!match.Success || TableStartRegex().IsMatch(line))
            {
                break;
            }

            string text = match.Groups["text"].Value.Trim();
            string prefix = match.Groups["prefix"].Value;
            if (prefix[^1] == ';' && TermRegex().Match(text) is { Success: true } term)
            {
                builder.Add(prefix, Contents(term.Groups["term"].Value), afterBlank);
                builder.Add(prefix[..^1] + ":", Contents(term.Groups["text"].Value), false);
            }
            else
            {
                builder.Add(prefix, Contents(text), afterBlank);
            }

            i++;
        }

        blocks.AddRange(builder.Build());
        return i;
    }

    private List<Block> Contents(string text)
    {
        var blocks = new List<Block>();
        IReadOnlyList<Inline> content = _inlines.Parse(text);

        // "void '''[[Clear]]'''(int left)" as a whole is code: split around its link it could not be searched for.
        Inline[] all = [.. InlineText.Descendants(content)];
        bool isPrototype = all.Any(i => i is StrongInline or LinkInline)
            && !all.Any(i => i is LineBreakInline or CodeBlockInline or AnchorInline)
            && SignatureFinder.IsPrototype(InlineText.Plain(content));
        AddParagraph(blocks, isPrototype ? [new CodeInline(content)] : content);
        return blocks;
    }

    [GeneratedRegex(@"__(?:NOTOC|TOC|FORCETOC|NOEDITSECTION|NOGALLERY|HIDDENCAT|NOINDEX|INDEX|NEWSECTIONLINK|START|END)__", RegexOptions.CultureInvariant)]
    private static partial Regex SwitchRegex();

    [GeneratedRegex(@"\[\[\s*Category\s*:[^\[\]\n]+\]\][ \t]*\n?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CategoryRegex();

    [GeneratedRegex(@"^\s*:*\s*\{\|", RegexOptions.CultureInvariant)]
    private static partial Regex TableStartRegex();

    [GeneratedRegex(@"^(?<open>={1,6})(?<title>.+?)(?<close>={1,6})$", RegexOptions.CultureInvariant)]
    private static partial Regex HeadingRegex();

    [GeneratedRegex(@"^-{4,}\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex RuleRegex();

    [GeneratedRegex(@"^(?<prefix>[*#:;]+)(?<text>.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex ListLineRegex();

    [GeneratedRegex(@"^(?:(?<term>[^\[\]<>]+?)\s:\s|(?<term>\w+):(?!//)(?=\S))(?<text>.+)$", RegexOptions.CultureInvariant)]
    private static partial Regex TermRegex();

    [GeneratedRegex(@"^\s*[""'\[A-Z][^;{}=]*(?:\s+[^\s;{}=]+){9,}[.!?]\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex ProseRegex();

    [GeneratedRegex(@"^\s*\uE000\d+\uE001\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex MarkerOnlyRegex();
}
