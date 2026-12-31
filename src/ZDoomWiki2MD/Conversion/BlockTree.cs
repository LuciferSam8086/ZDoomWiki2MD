using ZDoomWiki2MD.Conversion.Wikitext;

namespace ZDoomWiki2MD.Conversion;

internal static class BlockTree
{
    /// <summary>Every inline of the blocks, nested ones included, in document order.</summary>
    public static IEnumerable<Inline> Inlines(IEnumerable<Block> blocks) => blocks.SelectMany(block => block switch
    {
        HeadingBlock heading => InlineText.Descendants(heading.Content),
        ParagraphBlock paragraph => InlineText.Descendants(paragraph.Content),
        QuoteBlock quote => Inlines(quote.Content),
        ListBlock list => list.Items.SelectMany(item => Inlines(item.Content)),
        TableBlock table => InlineText.Descendants(table.Caption).Concat(table.Rows.SelectMany(row => row.Cells).SelectMany(cell => Inlines(cell.Content))),
        _ => [],
    });
}
