namespace ZDoomWiki2MD.Conversion.Wikitext;

/// <summary>Parses wikitext tables. Implemented in phase 3.</summary>
internal static class TableParser
{
    /// <param name="lines">From the <c>{|</c> line (without indentation) to the line before <c>|}</c>.</param>
    /// <param name="parseCell">Parses the content of a cell, nested tables included.</param>
    /// <param name="parseInline">Parses a caption.</param>
    /// <returns>
    /// Normally one <see cref="TableBlock"/>; the content itself for tables used only for layout.
    /// </returns>
    public static IReadOnlyList<Block> Parse(
        IReadOnlyList<string> lines,
        Func<string, IReadOnlyList<Block>> parseCell,
        Func<string, IReadOnlyList<Inline>> parseInline) => [];
}
