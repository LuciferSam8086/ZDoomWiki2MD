namespace ZDoomWiki2MD.Conversion.Wikitext;

/// <summary>
/// Builds nested lists from wikitext prefixes, by visual indentation. The wiki writes parameters as
/// <c>*name</c> followed by <c>:description</c>, which are two lists in HTML: here the description becomes
/// part of the item it describes.
/// </summary>
internal sealed class ListBuilder
{
    private readonly List<Node> _roots = [];
    private readonly List<Node> _open = [];

    /// <param name="prefix">Characters <c>*#:;</c> at the start of the line.</param>
    /// <param name="afterBlank">The line is separated from the previous one by a blank line.</param>
    public void Add(string prefix, List<Block> content, bool afterBlank)
    {
        if (content.Count == 0)
        {
            return;
        }

        int depth = prefix.Length;
        char kind = prefix[^1];
        if (kind == ':' && FindDescribed(depth, content, afterBlank) is { } described)
        {
            described.AddText(content);
            _open.RemoveRange(_open.IndexOf(described) + 1, _open.Count - _open.IndexOf(described) - 1);
            return;
        }

        _open.RemoveAll(node => node.Depth >= depth);
        var item = new Node(depth, kind, content);
        if (_open.Count > 0)
        {
            _open[^1].Children.Add(item);
        }
        else
        {
            _roots.Add(item);
        }

        _open.Add(item);
    }

    public IReadOnlyList<Block> Build()
    {
        // A lone indented or bold line is a paragraph, not a list.
        if (_roots is [{ Kind: ':' or ';', Children.Count: 0 } only])
        {
            return only.Kind == ';' && only.Content is [ParagraphBlock { Content: var term }]
                ? [new ParagraphBlock([new StrongInline(term)])]
                : only.Content;
        }

        return _roots.Count == 0 ? [] : [new ListBlock([.. _roots.Select(ToItem)])];
    }

    private Node? FindDescribed(int depth, List<Block> content, bool afterBlank)
    {
        Node? node = _open.LastOrDefault(open => open.Depth <= depth);
        if (node is null || (afterBlank && node.HasDescription))
        {
            return null;
        }

        if (node.Kind != ':')
        {
            return node;
        }

        // ":name" then ":description": only if the first is a bare name and the second is not.
        return node.Depth == depth && !node.HasDescription && IsName(node.Content) && !IsName(content) ? node : null;
    }

    private static bool IsName(List<Block> content) =>
        content is [ParagraphBlock { Content: var inlines }]
        && inlines.All(inline => inline is CodeInline or AnchorInline
            || (inline is StrongInline strong && strong.Content.All(i => i is CodeInline or AnchorInline))
            || (inline is TextInline text && string.IsNullOrWhiteSpace(text.Text)));

    private static ListItem ToItem(Node node)
    {
        var content = new List<Block>(node.Content);
        if (node.Children.Count > 0)
        {
            content.Add(new ListBlock([.. node.Children.Select(ToItem)]));
        }

        return new ListItem(node.Kind == '#', content);
    }

    private sealed class Node(int depth, char kind, List<Block> content)
    {
        public int Depth { get; } = depth;

        public char Kind { get; } = kind;

        public List<Block> Content { get; } = content;

        public List<Node> Children { get; } = [];

        public bool HasDescription { get; private set; }

        public void AddText(List<Block> text)
        {
            // After nested items the order must be kept, so the text becomes one of them.
            if (Children.Count > 0)
            {
                Children.Add(new Node(Depth + 1, '*', text));
                return;
            }

            HasDescription = true;
            foreach (Block block in text)
            {
                if (block is ParagraphBlock added && Content is [.., ParagraphBlock last])
                {
                    Content[^1] = new ParagraphBlock([.. last.Content, .. Separator(last), .. added.Content]);
                }
                else
                {
                    Content.Add(block);
                }
            }
        }

        private Inline[] Separator(ParagraphBlock before)
        {
            string text = InlineText.Plain(before.Content).TrimEnd();
            bool first = !_joined;
            _joined = true;
            return text.Length == 0 || text[^1] is '.' or ':' or ';' or '!' or '?' or ','
                ? [new TextInline(" ")]
                : [new TextInline(first ? ": " : "; ")];
        }

        private bool _joined;
    }
}
