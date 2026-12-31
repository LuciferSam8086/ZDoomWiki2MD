using System.Text;
using System.Text.RegularExpressions;

namespace ZDoomWiki2MD.Conversion.Wikitext;

/// <summary>
/// Splits wikitext into text, templates, arguments and literal tags, with the same stack algorithm as
/// MediaWiki, so that unbalanced braces degrade in the same way.
/// </summary>
internal sealed partial class PreprocessorParser
{
    private static readonly HashSet<string> s_literalTags =
        new(StringComparer.OrdinalIgnoreCase) { "nowiki", "pre", "syntaxhighlight", "source", "css", "gallery", "math" };

    private readonly string _text;
    private readonly List<Element> _stack = [];
    private Accumulator _output = new();

    private PreprocessorParser(string text) => _text = text;

    /// <param name="transcluded">Selects which of <c>noinclude</c> and <c>includeonly</c> is kept.</param>
    public static IReadOnlyList<PreNode> Parse(string text, bool transcluded)
    {
        if (transcluded)
        {
            text = KeepOnlyInclude(text);
        }

        return new PreprocessorParser(text).Run(transcluded);
    }

    private static string KeepOnlyInclude(string text)
    {
        const string Open = "<onlyinclude>";
        const string Close = "</onlyinclude>";
        int start = text.IndexOf(Open, StringComparison.OrdinalIgnoreCase);
        if (start < 0 || text.IndexOf(Close, start, StringComparison.OrdinalIgnoreCase) < 0)
        {
            return text;
        }

        var result = new StringBuilder();
        while (start >= 0)
        {
            start += Open.Length;
            int end = text.IndexOf(Close, start, StringComparison.OrdinalIgnoreCase);
            result.Append(end < 0 ? text[start..] : text[start..end]);
            start = end < 0 ? -1 : text.IndexOf(Open, end, StringComparison.OrdinalIgnoreCase);
        }

        return result.ToString();
    }

    private List<PreNode> Run(bool transcluded)
    {
        int i = 0;
        while (i < _text.Length)
        {
            char c = _text[i];
            switch (c)
            {
                case '<':
                    i = ReadAngle(i, transcluded);
                    break;
                case '{':
                case '[':
                    int open = CountRun(i, c);
                    if (open >= 2)
                    {
                        _stack.Add(new Element(c, open));
                    }
                    else
                    {
                        Current.Add(c);
                    }

                    i += open;
                    break;
                case '}' when Top is { Open: '{' }:
                    i = CloseBraces(i);
                    break;
                case ']' when Top is { Open: '[' }:
                    i = CloseBrackets(i);
                    break;
                case '=' when Top is { Open: '{', InHeading: false } element && StartsHeading(i):
                    element.InHeading = true;
                    int marks = CountRun(i, '=');
                    Current.Add(new string('=', marks));
                    i += marks;
                    break;
                case '\n' when Top is { InHeading: true } element:
                    element.InHeading = false;
                    Current.Add(c);
                    i++;
                    break;
                case '|' when Top is { Open: '{', InHeading: false } element:
                    element.NextPart();
                    i++;
                    break;
                case '=' when Top is { Open: '{', CanSplitName: true, InHeading: false } element:
                    element.SplitName();
                    i++;
                    break;
                default:
                    Current.Add(c);
                    i++;
                    break;
            }
        }

        while (_stack.Count > 0)
        {
            FlattenTop();
        }

        return _output.ToNodes();
    }

    private Element? Top => _stack.Count > 0 ? _stack[^1] : null;

    private Accumulator Current => Top?.Current ?? _output;

    /// <summary>A single <c>=</c> at the start of a line still separates the name of an argument.</summary>
    private bool StartsHeading(int index) =>
        index > 0 && _text[index - 1] == '\n' && CountRun(index, '=') >= 2;

    private int CountRun(int index, char c)
    {
        int end = index;
        while (end < _text.Length && _text[end] == c)
        {
            end++;
        }

        return end - index;
    }

    private int CloseBraces(int index)
    {
        int count = CountRun(index, '}');
        Element element = Top!;
        int match = Math.Min(3, Math.Min(count, element.Count));
        if (match < 2)
        {
            Current.Add(new string('}', count));
            return index + count;
        }

        _stack.RemoveAt(_stack.Count - 1);
        IReadOnlyList<PrePart> parts = element.ToParts();
        PreNode node = match == 3 ? new PreArgument(parts) : new PreTemplate(parts);

        int remaining = element.Count - match;
        if (remaining >= 2)
        {
            _stack.Add(new Element('{', remaining));
        }
        else if (remaining == 1)
        {
            Current.Add('{');
        }

        Current.Add(node);
        return index + match;
    }

    private int CloseBrackets(int index)
    {
        int count = CountRun(index, ']');
        if (count < 2)
        {
            Current.Add(']');
            return index + 1;
        }

        int used = Math.Min(count, Top!.Count);
        FlattenTop();
        Current.Add(new string(']', used));
        return index + used;
    }

    /// <summary>The top element turned out to be plain text: moves it to its parent as it was written.</summary>
    private void FlattenTop()
    {
        Element element = Top!;
        _stack.RemoveAt(_stack.Count - 1);
        element.AppendRawTo(Current);
    }

    private int ReadAngle(int index, bool transcluded)
    {
        if (string.CompareOrdinal(_text, index, "<!--", 0, 4) == 0)
        {
            return SkipComment(index);
        }

        Match include = IncludeTagRegex().Match(_text, index);
        if (include.Success)
        {
            string name = include.Groups[1].Value;
            bool dropped = transcluded
                ? name.Equals("noinclude", StringComparison.OrdinalIgnoreCase)
                : name.Equals("includeonly", StringComparison.OrdinalIgnoreCase);
            if (!dropped || include.Value.StartsWith("</", StringComparison.Ordinal))
            {
                return index + include.Length;
            }

            int close = _text.IndexOf("</" + name, index, StringComparison.OrdinalIgnoreCase);
            int end = close < 0 ? -1 : _text.IndexOf('>', close);
            return end < 0 ? _text.Length : end + 1;
        }

        Match tag = LiteralTagRegex().Match(_text, index);
        if (tag.Success && s_literalTags.Contains(tag.Groups["name"].Value))
        {
            string name = tag.Groups["name"].Value;
            string attributes = tag.Groups["attributes"].Value;
            int start = index + tag.Length;
            if (attributes.EndsWith('/'))
            {
                Current.Add(new PreLiteralTag(name.ToLowerInvariant(), attributes[..^1], ""));
                return start;
            }

            Match close = Regex.Match(_text[start..], $@"</{name}\s*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (close.Success)
            {
                Current.Add(new PreLiteralTag(name.ToLowerInvariant(), attributes, _text.Substring(start, close.Index)));
                return start + close.Index + close.Length;
            }
        }

        Current.Add('<');
        return index + 1;
    }

    /// <summary>A comment alone on its line disappears together with the line.</summary>
    private int SkipComment(int index)
    {
        int close = _text.IndexOf("-->", index + 4, StringComparison.Ordinal);
        if (close < 0)
        {
            return _text.Length;
        }

        int end = close + 3;
        int lineStart = index;
        while (lineStart > 0 && _text[lineStart - 1] is ' ' or '\t')
        {
            lineStart--;
        }

        int lineEnd = end;
        while (lineEnd < _text.Length && _text[lineEnd] is ' ' or '\t')
        {
            lineEnd++;
        }

        bool alone = lineStart > 0 && _text[lineStart - 1] == '\n' && lineEnd < _text.Length && _text[lineEnd] == '\n';
        if (alone)
        {
            Current.TrimEnd(index - lineStart);
            return lineEnd + 1;
        }

        return end;
    }

    [GeneratedRegex(@"\G</?(noinclude|includeonly|onlyinclude)\s*/?>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex IncludeTagRegex();

    [GeneratedRegex(@"\G<(?<name>[a-z]+)(?<attributes>(?:\s[^>]*)?/?)>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LiteralTagRegex();

    private sealed class Accumulator
    {
        private readonly List<PreNode> _nodes = [];
        private readonly StringBuilder _text = new();

        public void Add(char c) => _text.Append(c);

        public void Add(string text) => _text.Append(text);

        public void Add(PreNode node)
        {
            Flush();
            _nodes.Add(node);
        }

        public void Add(Accumulator other)
        {
            foreach (PreNode node in other.ToNodes())
            {
                if (node is PreText text)
                {
                    Add(text.Text);
                }
                else
                {
                    Add(node);
                }
            }
        }

        public void TrimEnd(int count) => _text.Length -= Math.Min(count, _text.Length);

        public List<PreNode> ToNodes()
        {
            Flush();
            return _nodes;
        }

        private void Flush()
        {
            if (_text.Length > 0)
            {
                _nodes.Add(new PreText(_text.ToString()));
                _text.Clear();
            }
        }
    }

    private sealed class Element(char open, int count)
    {
        private readonly List<(Accumulator? Name, Accumulator Value)> _parts = [(null, new Accumulator())];

        public char Open { get; } = open;

        public int Count { get; } = count;

        /// <summary>In a heading line, pipes and equals signs do not separate arguments.</summary>
        public bool InHeading { get; set; }

        public Accumulator Current => _parts[^1].Value;

        public bool CanSplitName => _parts.Count > 1 && _parts[^1].Name is null;

        public void NextPart() => _parts.Add((null, new Accumulator()));

        public void SplitName() => _parts[^1] = (_parts[^1].Value, new Accumulator());

        public IReadOnlyList<PrePart> ToParts() =>
            [.. _parts.Select(part => new PrePart(part.Name?.ToNodes(), part.Value.ToNodes()))];

        public void AppendRawTo(Accumulator target)
        {
            target.Add(new string(Open, Count));
            for (int i = 0; i < _parts.Count; i++)
            {
                if (i > 0)
                {
                    target.Add('|');
                }

                if (_parts[i].Name is { } name)
                {
                    target.Add(name);
                    target.Add('=');
                }

                target.Add(_parts[i].Value);
            }
        }
    }
}
