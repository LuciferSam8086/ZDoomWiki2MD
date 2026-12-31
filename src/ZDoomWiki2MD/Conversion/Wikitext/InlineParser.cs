using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD.Conversion.Wikitext;

/// <summary>Parses the inline markup of expanded wikitext. Unknown tags are syntax placeholders and stay as text.</summary>
internal sealed partial class InlineParser(PageState state)
{
    private static readonly Dictionary<string, string> s_interwikis = new(StringComparer.OrdinalIgnoreCase)
    {
        ["doomwiki"] = "https://doomwiki.org/wiki/",
        ["wikipedia"] = "https://en.wikipedia.org/wiki/",
        ["zandronum"] = "https://wiki.zandronum.com/",
        ["eternity"] = "https://eternity.youfailit.net/wiki/",
        ["vgmpf"] = "https://www.vgmpf.com/Wiki/index.php?title=",
        ["multimedia"] = "https://wiki.multimedia.cx/index.php/",
        ["shikadi"] = "https://moddingwiki.shikadi.net/wiki/",
    };

    // Shown as their content: they only change the look, or their meaning is lost without a page.
    private static readonly HashSet<string> s_transparentTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "u", "font", "span", "small", "big", "sub", "div", "center", "p", "ul", "ol", "dl", "dd", "dt", "ins",
        "tr", "td", "th", "table", "tbody", "abbr", "q", "wbr", "hr", "section", "ref", "references",
        "noinclude", "includeonly", "onlyinclude", "li", "nowiki", "caption", "blockquote",
    };

    private enum Scope
    {
        Root,
        Strong,
        Emphasis,
        Code,
        Strike,
        Superscript,
    }

    public IReadOnlyList<Inline> Parse(string text) => new Run(this, text).Parse();

    private sealed class Run(InlineParser parser, string text)
    {
        private readonly List<(Scope Kind, bool ByTag, List<Inline> Content)> _scopes = [(Scope.Root, false, [])];
        private readonly StringBuilder _pending = new();
        private int _index;

        public IReadOnlyList<Inline> Parse()
        {
            while (_index < text.Length)
            {
                char c = text[_index];
                bool handled = c switch
                {
                    '\'' => ReadQuotes(),
                    '[' => ReadInternalLink() || ReadExternalLink(),
                    '<' => ReadTag(),
                    '&' => ReadEntity(),
                    'h' or 'f' => ReadBareUrl(),
                    PageState.MarkerStart => ReadMarker(),
                    PageState.QuoteStart or PageState.QuoteEnd => Skip(1),
                    _ => false,
                };
                if (!handled)
                {
                    _pending.Append(c);
                    _index++;
                }
            }

            while (_scopes.Count > 1)
            {
                CloseTop();
            }

            Flush();
            return _scopes[0].Content;
        }

        private bool Skip(int count)
        {
            _index += count;
            return true;
        }

        private void Flush()
        {
            if (_pending.Length > 0)
            {
                _scopes[^1].Content.Add(new TextInline(_pending.ToString()));
                _pending.Clear();
            }
        }

        private void Add(Inline inline)
        {
            Flush();
            _scopes[^1].Content.Add(inline);
        }

        private void Open(Scope kind, bool byTag)
        {
            Flush();
            _scopes.Add((kind, byTag, []));
        }

        private void CloseTop()
        {
            Flush();
            (Scope kind, _, List<Inline> content) = _scopes[^1];
            _scopes.RemoveAt(_scopes.Count - 1);
            List<Inline> parent = _scopes[^1].Content;
            if (content.Count == 0)
            {
                return;
            }

            // Markup inside code only changes its look.
            bool inCode = _scopes.Exists(scope => scope.Kind == Scope.Code);
            switch (kind)
            {
                case Scope.Code when !inCode:
                    parent.Add(new CodeInline(content));
                    break;
                case Scope.Strong when !inCode:
                    parent.Add(new StrongInline(content));
                    break;
                case Scope.Emphasis when !inCode:
                    parent.Add(new EmphasisInline(content));
                    break;
                case Scope.Strike when !inCode:
                    parent.Add(new StrikeInline(content));
                    break;
                case Scope.Superscript when IsExponent(content, parent):
                    parent.Add(new TextInline("^"));
                    parent.AddRange(content);
                    break;
                default:
                    parent.AddRange(content);
                    break;
            }
        }

        private static bool IsExponent(List<Inline> content, List<Inline> before)
        {
            string left = InlineText.Plain(before);
            return left.Length > 0 && char.IsLetterOrDigit(left[^1]) && InlineText.Plain(content).All(c => char.IsAsciiDigit(c) || c == '-');
        }

        /// <summary>Closes the scope and what was left open inside it. False if it is not open.</summary>
        private bool Close(Scope kind, bool byTag)
        {
            int position = _scopes.FindLastIndex(scope => scope.Kind == kind && scope.ByTag == byTag);
            if (position <= 0)
            {
                return false;
            }

            var reopened = new List<(Scope Kind, bool ByTag)>();
            while (_scopes.Count > position + 1)
            {
                reopened.Insert(0, (_scopes[^1].Kind, _scopes[^1].ByTag));
                CloseTop();
            }

            CloseTop();
            foreach ((Scope inner, bool tag) in reopened)
            {
                Open(inner, tag);
            }

            return true;
        }

        private void Toggle(Scope kind)
        {
            if (!Close(kind, byTag: false))
            {
                Open(kind, byTag: false);
            }
        }

        private bool ReadQuotes()
        {
            int end = _index;
            while (end < text.Length && text[end] == '\'')
            {
                end++;
            }

            int count = end - _index;
            if (count < 2)
            {
                return false;
            }

            bool strongOpen = _scopes.Exists(s => s is { Kind: Scope.Strong, ByTag: false });
            bool emphasisOpen = _scopes.Exists(s => s is { Kind: Scope.Emphasis, ByTag: false });

            // An unmatched pair is an empty ZScript name, as in SetState('').
            bool hasLater = text.IndexOf("''", end, StringComparison.Ordinal) >= 0;
            if (count == 2 && !hasLater && !strongOpen && !emphasisOpen)
            {
                return false;
            }

            _index = end;
            switch (count)
            {
                case 2:
                    Toggle(Scope.Emphasis);
                    break;
                case 3 or 4:
                    if (count == 4)
                    {
                        _pending.Append('\'');
                    }

                    Toggle(Scope.Strong);
                    break;
                default:
                    _pending.Append('\'', count - 5);
                    if (emphasisOpen && !strongOpen)
                    {
                        Toggle(Scope.Emphasis);
                        Toggle(Scope.Strong);
                    }
                    else if (strongOpen && !emphasisOpen)
                    {
                        Toggle(Scope.Strong);
                        Toggle(Scope.Emphasis);
                    }
                    else
                    {
                        Toggle(Scope.Strong);
                        Toggle(Scope.Emphasis);
                    }

                    break;
            }

            return true;
        }

        private bool ReadMarker()
        {
            int end = text.IndexOf(PageState.MarkerEnd, _index);
            LiteralItem item = parser.State.GetLiteral(text[(_index + 1)..end]);
            _index = end + 1;
            switch (item)
            {
                case LiteralText literal:
                    _pending.Append(literal.Text);
                    break;
                case LiteralCode { Inline: true } code:
                    Add(new CodeInline([new TextInline(code.Code)]));
                    break;
                case LiteralCode code:
                    Add(new CodeBlockInline(new CodeBlock(code.Language, code.Code)));
                    break;
            }

            return true;
        }

        private bool ReadEntity()
        {
            Match match = EntityRegex().Match(text, _index);
            if (!match.Success)
            {
                return false;
            }

            string decoded = WebUtility.HtmlDecode(match.Value);
            if (decoded == match.Value)
            {
                return false;
            }

            _pending.Append(decoded);
            return Skip(match.Length);
        }

        private bool ReadTag()
        {
            Match match = TagRegex().Match(text, _index);
            if (!match.Success)
            {
                return false;
            }

            string name = match.Groups["name"].Value.ToLowerInvariant();
            bool closing = match.Groups["close"].Length > 0;
            string attributes = match.Groups["attributes"].Value;
            Scope? scope = name switch
            {
                "b" or "strong" => Scope.Strong,
                "i" or "em" or "var" or "cite" or "dfn" => Scope.Emphasis,
                "code" or "tt" or "kbd" or "samp" => Scope.Code,
                "s" or "del" or "strike" => Scope.Strike,
                "sup" => Scope.Superscript,
                _ => null,
            };

            if (name == "br")
            {
                Add(new LineBreakInline());
            }
            else if (scope is { } kind)
            {
                if (closing)
                {
                    Close(kind, byTag: true);
                }
                else if (!attributes.EndsWith('/'))
                {
                    Open(kind, byTag: true);
                }
            }
            else if (!s_transparentTags.Contains(name))
            {
                return false;
            }
            else if (!closing && IdRegex().Match(attributes) is { Success: true } id)
            {
                Add(new AnchorInline(WebUtility.HtmlDecode(id.Groups[1].Value)));
            }

            return Skip(match.Length);
        }

        private bool ReadBareUrl()
        {
            if (_index > 0 && char.IsLetterOrDigit(text[_index - 1]))
            {
                return false;
            }

            Match match = UrlRegex().Match(text, _index);
            if (!match.Success)
            {
                return false;
            }

            string url = match.Value.TrimEnd('.', ',', ';', ':', '!', '?', '\'');
            if (url.EndsWith(')') && !url.Contains('('))
            {
                url = url[..^1];
            }

            Add(new ExternalLinkInline(WebUtility.HtmlDecode(url), []));
            return Skip(url.Length);
        }

        private bool ReadExternalLink()
        {
            Match match = ExternalLinkRegex().Match(text, _index);
            if (!match.Success)
            {
                return false;
            }

            // The text can contain brackets, for example of an image.
            int start = _index + match.Length;
            int end = start;
            for (int depth = 1; ; end++)
            {
                if (end == text.Length || text[end] == '\n')
                {
                    return false;
                }

                depth += text[end] == '[' ? 1 : text[end] == ']' ? -1 : 0;
                if (depth == 0)
                {
                    break;
                }
            }

            string url = match.Groups["url"].Value;
            string scheme = url.StartsWith("//", StringComparison.Ordinal) ? "https:" : "";
            Add(new ExternalLinkInline(scheme + WebUtility.HtmlDecode(url), parser.Parse(text[start..end].Trim())));
            return Skip(end + 1 - _index);
        }

        private bool ReadInternalLink()
        {
            if (string.CompareOrdinal(text, _index, "[[", 0, 2) != 0 || FindLinkEnd(_index) is not { } end)
            {
                return false;
            }

            string content = text[(_index + 2)..end];
            int next = end + 2;
            List<string> parts = SplitPipes(content);
            string target = parts[0].Trim();
            if (target.Length == 0 || target.Split('#')[0].AsSpan().IndexOfAny("[]{}<>\n\uE000") >= 0)
            {
                return false;
            }

            target = Uri.UnescapeDataString(WebUtility.HtmlDecode(target));
            bool explicitLink = target.StartsWith(':');
            string title = target.TrimStart(':').Trim();
            string? fragment = null;
            int hash = title.IndexOf('#');
            if (hash >= 0)
            {
                fragment = title[(hash + 1)..].Trim();
                title = title[..hash].Trim();
            }

            int colon = title.IndexOf(':');
            string prefix = colon > 0 ? title[..colon].Trim() : "";
            string normalized = WikiTitle.Normalize(title);
            if (!explicitLink && normalized.StartsWith("Category:", StringComparison.Ordinal))
            {
                parser.State.Categories.Add(normalized["Category:".Length..]);
                return Skip(next - _index);
            }

            if (!explicitLink && normalized.StartsWith("File:", StringComparison.Ordinal))
            {
                Add(new ImageInline(normalized["File:".Length..], Caption(parts)));
                return Skip(next - _index);
            }

            string label = parts.Count > 1 ? string.Join('|', parts.Skip(1)) : "";
            IReadOnlyList<Inline> shown;
            if (label.Trim().Length == 0)
            {
                // The pipe trick hides the namespace.
                string visible = parts.Count > 1 && colon > 0 ? title[(colon + 1)..].Trim() : target.TrimStart(':').Replace('_', title.Contains(' ') ? ' ' : '_');
                shown = [new TextInline(visible.TrimStart('#'))];
            }
            else
            {
                shown = parser.Parse(label);
            }

            // Letters right after the link belong to its text: [[monster]]s.
            int tail = next;
            while (tail < text.Length && char.IsAsciiLetterLower(text[tail]))
            {
                tail++;
            }

            if (tail > next)
            {
                shown = [.. shown, new TextInline(text[next..tail])];
            }

            if (s_interwikis.TryGetValue(prefix, out string? address))
            {
                string path = title[(colon + 1)..].Trim().Replace(' ', '_') + (string.IsNullOrEmpty(fragment) ? "" : "#" + fragment.Replace(' ', '_'));
                Add(new ExternalLinkInline(address + path, shown));
            }
            else
            {
                string destination = title.Length == 0 ? WikiTitle.Normalize(parser.State.Page.Title) : normalized;
                Add(new LinkInline(new LinkTarget(destination, string.IsNullOrEmpty(fragment) ? null : fragment), shown));
            }

            return Skip(tail - _index);
        }

        private int? FindLinkEnd(int start)
        {
            int depth = 0;
            for (int i = start; i < text.Length - 1; i++)
            {
                if (text[i] == '[' && text[i + 1] == '[')
                {
                    depth++;
                    i++;
                }
                else if (text[i] == ']' && text[i + 1] == ']')
                {
                    if (--depth == 0)
                    {
                        return i;
                    }

                    i++;
                }
            }

            return null;
        }

        private static List<string> SplitPipes(string content)
        {
            var parts = new List<string>();
            int depth = 0;
            int start = 0;
            for (int i = 0; i < content.Length; i++)
            {
                char c = content[i];
                depth += c == '[' ? 1 : c == ']' ? -1 : 0;
                if (c == '|' && depth <= 0)
                {
                    parts.Add(content[start..i]);
                    start = i + 1;
                }
            }

            parts.Add(content[start..]);
            return parts;
        }

        private IReadOnlyList<Inline> Caption(List<string> parts)
        {
            string? caption = parts.Skip(1).LastOrDefault(part => !ImageOptionRegex().IsMatch(part));
            return string.IsNullOrWhiteSpace(caption) ? [] : parser.Parse(caption.Trim());
        }
    }

    private PageState State { get; } = state;

    [GeneratedRegex(@"\G&(?:#\d{1,7}|#x[0-9a-f]{1,6}|[a-z][a-z0-9]{1,30});", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EntityRegex();

    [GeneratedRegex(@"\G<(?<close>/?)(?<name>[a-z][a-z0-9]*)(?<attributes>(?:\s[^<>]*)?/?)>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TagRegex();

    [GeneratedRegex(@"\bid\s*=\s*[""']?([^""'>]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex IdRegex();

    [GeneratedRegex(@"\G(?:https?|ftp)://[^\s<>\[\]""|\uE000-\uE003]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UrlRegex();

    [GeneratedRegex(@"\G\[(?<url>(?:(?:https?|ftp|irc)://|//|mailto:)[^\s\]<>""]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExternalLinkRegex();

    [GeneratedRegex(@"^\s*(?:thumb(?:nail)?|frame(?:d|less)?|border|left|right|center|none|middle|top|bottom|baseline|text-top|text-bottom|sub|super|upright.*|\d*\s*(?:x\s*\d+)?\s*px|(?:link|alt|class|page|lang|thumb)\s*=.*|)\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ImageOptionRegex();
}
