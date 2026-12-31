namespace ZDoomWiki2MD.Conversion.Wikitext;

internal abstract record Inline;

internal sealed record TextInline(string Text) : Inline;

/// <summary>Inline code. The content may still contain links, resolved when writing.</summary>
internal sealed record CodeInline(IReadOnlyList<Inline> Content) : Inline;

internal sealed record StrongInline(IReadOnlyList<Inline> Content) : Inline;

internal sealed record EmphasisInline(IReadOnlyList<Inline> Content) : Inline;

internal sealed record StrikeInline(IReadOnlyList<Inline> Content) : Inline;

internal sealed record LinkInline(LinkTarget Target, IReadOnlyList<Inline> Content) : Inline;

/// <param name="Content">Empty if the link has no text.</param>
internal sealed record ExternalLinkInline(string Url, IReadOnlyList<Inline> Content) : Inline;

internal sealed record ImageInline(string FileName, IReadOnlyList<Inline> Caption) : Inline;

/// <summary>Invisible link destination: <c>&lt;span id&gt;</c>.</summary>
internal sealed record AnchorInline(string Id) : Inline;

internal sealed record LineBreakInline : Inline;

/// <summary>A code block found in the middle of a line. The block parser moves it out of the text.</summary>
internal sealed record CodeBlockInline(CodeBlock Block) : Inline;

internal abstract record Block;

/// <param name="Level">Level in the wikitext, normalized later.</param>
internal sealed record HeadingBlock(int Level, IReadOnlyList<Inline> Content) : Block;

internal sealed record ParagraphBlock(IReadOnlyList<Inline> Content) : Block;

/// <param name="TagLanguage">Value of the <c>lang</c> attribute.</param>
internal sealed record CodeBlock(string? TagLanguage, string Code) : Block
{
    /// <summary>Fence language, decided once the context is known.</summary>
    public string Language { get; init; } = "";
}

internal sealed record QuoteBlock(IReadOnlyList<Block> Content) : Block;

internal sealed record ListBlock(IReadOnlyList<ListItem> Items) : Block;

/// <param name="Content">Blocks of the item; the first is normally a paragraph.</param>
internal sealed record ListItem(bool Ordered, IReadOnlyList<Block> Content);

internal sealed record TableBlock(IReadOnlyList<Inline> Caption, IReadOnlyList<TableRow> Rows) : Block;

internal sealed record TableRow(IReadOnlyList<TableCell> Cells);

internal sealed record TableCell(bool IsHeader, int ColumnSpan, int RowSpan, IReadOnlyList<Block> Content);

internal static class InlineText
{
    /// <summary>Visible text without any markup, spaces unchanged.</summary>
    public static string Plain(IEnumerable<Inline> content) => string.Concat(content.Select(Plain));

    private static string Plain(Inline inline) => inline switch
    {
        TextInline text => text.Text,
        CodeInline code => Plain(code.Content),
        StrongInline strong => Plain(strong.Content),
        EmphasisInline emphasis => Plain(emphasis.Content),
        StrikeInline strike => Plain(strike.Content),
        LinkInline link => Plain(link.Content),
        ExternalLinkInline link => link.Content.Count > 0 ? Plain(link.Content) : link.Url,
        LineBreakInline => "\n",
        CodeBlockInline block => block.Block.Code,
        _ => "",
    };

    /// <summary>Every node of the tree, parents first.</summary>
    public static IEnumerable<Inline> Descendants(IEnumerable<Inline> content)
    {
        foreach (Inline inline in content)
        {
            yield return inline;
            foreach (Inline child in Descendants(Children(inline)))
            {
                yield return child;
            }
        }
    }

    private static IReadOnlyList<Inline> Children(Inline inline) => inline switch
    {
        CodeInline code => code.Content,
        StrongInline strong => strong.Content,
        EmphasisInline emphasis => emphasis.Content,
        StrikeInline strike => strike.Content,
        LinkInline link => link.Content,
        ExternalLinkInline link => link.Content,
        ImageInline image => image.Caption,
        _ => [],
    };
}
