using ZDoomWiki2MD.Conversion.Wikitext;

namespace ZDoomWiki2MD.Conversion;

/// <summary>Heading structure of a page.</summary>
internal static class Outline
{
    private const int MaxLevel = 6;

    /// <summary>
    /// Removes sections without content, then renumbers levels from 2 without gaps. A first heading that only
    /// repeats the title disappears.
    /// </summary>
    public static IReadOnlyList<Block> Normalize(IReadOnlyList<Block> blocks, string title)
    {
        var kept = new List<Block>();
        for (int i = blocks.Count - 1; i >= 0; i--)
        {
            if (blocks[i] is HeadingBlock heading)
            {
                bool hasContent = kept.Count > 0 && (kept[^1] is not HeadingBlock next || next.Level > heading.Level);
                if (!hasContent || SignatureFinder.Collapse(InlineText.Plain(heading.Content)).Length == 0)
                {
                    continue;
                }
            }

            kept.Add(blocks[i]);
        }

        kept.Reverse();
        if (kept.Count > 0 && kept[0] is HeadingBlock first
            && SignatureFinder.Collapse(InlineText.Plain(first.Content)).Replace('_', ' ').Equals(title.Replace('_', ' '), StringComparison.OrdinalIgnoreCase))
        {
            kept.RemoveAt(0);
        }

        var open = new Stack<int>();
        for (int i = 0; i < kept.Count; i++)
        {
            if (kept[i] is HeadingBlock heading)
            {
                while (open.TryPeek(out int level) && level >= heading.Level)
                {
                    open.Pop();
                }

                open.Push(heading.Level);
                kept[i] = heading with { Level = Math.Min(MaxLevel, open.Count + 1) };
            }
        }

        return kept;
    }

    /// <summary>Headings by their text, and explicit ids: these have no Markdown target, so the id itself is the fragment.</summary>
    public static IReadOnlyList<PageAnchor> FindAnchors(string title, IEnumerable<Block> blocks)
    {
        var anchors = new List<PageAnchor>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        var slugger = new Slugger();
        slugger.Next(title);

        void Add(string name, string fragment)
        {
            string key = AnchorName.Normalize(name);
            string unique = key;

            // MediaWiki numbers repeated headings from 2.
            for (int i = 2; !names.Add(unique); i++)
            {
                unique = $"{key} {i}";
            }

            anchors.Add(new PageAnchor(unique, fragment));
        }

        string section = "";
        foreach (Block block in blocks)
        {
            if (block is HeadingBlock heading)
            {
                string text = SignatureFinder.Collapse(InlineText.Plain(heading.Content));
                string slug = slugger.Next(text);
                section = slug;
                Add(text, slug);
                foreach (AnchorInline anchor in InlineText.Descendants(heading.Content).OfType<AnchorInline>())
                {
                    if (AnchorName.Normalize(anchor.Id) != AnchorName.Normalize(text))
                    {
                        Add(anchor.Id, slug);
                    }
                }
            }
            else
            {
                Inline[] inlines = [.. BlockTree.Inlines([block])];
                string text = string.Concat(inlines.OfType<TextInline>().Select(inline => inline.Text));
                foreach (AnchorInline anchor in inlines.OfType<AnchorInline>())
                {
                    // An id that is not visible cannot be searched for: its section is a better destination.
                    string fragment = text.Contains(anchor.Id.Trim(), StringComparison.Ordinal) ? anchor.Id.Trim().Replace(' ', '_') : section;
                    if (fragment.Length > 0 && !names.Contains(AnchorName.Normalize(anchor.Id)))
                    {
                        Add(anchor.Id, fragment);
                    }
                }
            }
        }

        return anchors;
    }
}
