using ZDoomWiki2MD.Conversion.Wikitext;

namespace ZDoomWiki2MD.Conversion;

/// <summary>Class trees, written as lines that start with spaces and an arrow, become nested lists.</summary>
internal static class Hierarchies
{
    public static IReadOnlyList<Block> ToLists(IReadOnlyList<Block> blocks)
    {
        var result = new List<Block>(blocks.Count);
        int i = 0;
        while (i < blocks.Count)
        {
            if (Match(blocks[i]) is null)
            {
                result.Add(blocks[i++]);
                continue;
            }

            var builder = new ListBuilder();
            var indents = new List<int>();
            while (i < blocks.Count && Match(blocks[i]) is { } line)
            {
                indents.RemoveAll(indent => indent >= line.Indent);
                indents.Add(line.Indent);
                builder.Add(new string('*', indents.Count), [line.Paragraph], afterBlank: false);
                i++;
            }

            result.AddRange(builder.Build());
        }

        return result;
    }

    private static (int Indent, ParagraphBlock Paragraph)? Match(Block block)
    {
        if (block is not ParagraphBlock { Content: [TextInline first, ..] content })
        {
            return null;
        }

        string text = first.Text.TrimStart();
        return text.StartsWith('→')
            ? (first.Text.Length - text.Length, new ParagraphBlock([new TextInline(text[1..].TrimStart()), .. content.Skip(1)]))
            : null;
    }
}
