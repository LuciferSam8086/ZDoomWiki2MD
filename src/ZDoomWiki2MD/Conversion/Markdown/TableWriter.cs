using System.Text;
using System.Text.RegularExpressions;
using ZDoomWiki2MD.Conversion.Wikitext;

namespace ZDoomWiki2MD.Conversion.Markdown;

/// <summary>Writes tables: as Markdown tables if every cell fits on a line, otherwise as lists.</summary>
internal static partial class TableWriter
{
    private const int MaxListItems = 10;
    private const int MaxItemLength = 100;

    /// <param name="Text">Rendered content, the same in every row that the cell covers.</param>
    /// <param name="IsTitle">A header cell that spans the whole table.</param>
    private sealed record Slot(string Text, bool IsHeader, bool IsTitle);

    private static readonly Slot s_empty = new("", false, false);

    public static string Write(TableBlock table, MarkdownWriter writer)
    {
        bool compact = table.Rows.SelectMany(row => row.Cells).All(cell => FitsOnLine(cell.Content));
        string caption = writer.Inlines(table.Caption);
        List<Slot[]> grid = Grid(table, writer, compact);

        var parts = new List<string>();
        if (caption.Length > 0)
        {
            parts.Add(Bold(caption));
        }

        Slot[]? header = null;
        if (grid.Count > 0 && IsTitleRow(grid[0]))
        {
            parts.Add(Bold(grid[0].First(slot => slot.IsTitle).Text));
            grid.RemoveAt(0);
        }

        if (grid.Count > 0 && !IsTitleRow(grid[0]) && grid[0].All(slot => slot.IsHeader || slot.Text.Length == 0))
        {
            header = grid[0];
            grid.RemoveAt(0);
        }

        if (header is not null || grid.Count > 0)
        {
            parts.Add(compact ? Table(header, grid) : List(header, grid));
        }

        return string.Join("\n\n", parts);
    }

    /// <summary>One slot per row and column, without the rows and columns that are entirely empty.</summary>
    private static List<Slot[]> Grid(TableBlock table, MarkdownWriter writer, bool compact)
    {
        var rows = new List<Dictionary<int, Slot>>();
        for (int i = 0; i < table.Rows.Count; i++)
        {
            rows.Add([]);
        }

        int width = 0;
        var titles = new List<(int Row, int Column, int Span)>();
        for (int r = 0; r < table.Rows.Count; r++)
        {
            int column = 0;
            foreach (TableCell cell in table.Rows[r].Cells)
            {
                while (rows[r].ContainsKey(column))
                {
                    column++;
                }

                string text = Cell(cell.Content, writer, compact);
                if (cell.IsHeader && table.Rows[r].Cells.Count == 1)
                {
                    titles.Add((r, column, cell.ColumnSpan));
                }

                for (int down = 0; down < cell.RowSpan && r + down < rows.Count; down++)
                {
                    // A destination is linked only the first time, so copies keep the text only.
                    string value = down == 0 ? text : WithoutLinks(text);
                    for (int right = 0; right < cell.ColumnSpan; right++)
                    {
                        rows[r + down].TryAdd(column + right, new Slot(right == 0 ? value : "", cell.IsHeader, false));
                    }
                }

                column += cell.ColumnSpan;
                width = Math.Max(width, column);
            }
        }

        foreach ((int row, int column, int span) in titles)
        {
            if (width > 1 && span >= width)
            {
                rows[row][column] = rows[row][column] with { IsTitle = true };
            }
        }

        List<Slot[]> grid = [.. rows.Select(row => Enumerable.Range(0, width).Select(c => row.GetValueOrDefault(c, s_empty)).ToArray())];
        grid.RemoveAll(row => row.All(slot => slot.Text.Length == 0));
        int[] used = [.. Enumerable.Range(0, width).Where(c => grid.Any(row => row[c].Text.Length > 0))];
        return [.. grid.Select(row => used.Select(c => row[c]).ToArray())];
    }

    private static bool IsTitleRow(Slot[] row) => row.Any(slot => slot.IsTitle);

    private static bool FitsOnLine(IReadOnlyList<Block> blocks) => blocks.All(block => block switch
    {
        ParagraphBlock => true,
        QuoteBlock quote => quote.Content.All(inner => inner is ParagraphBlock),
        ListBlock list => list.Items.Count <= MaxListItems && list.Items.All(item =>
            item.Content.All(inner => inner is ParagraphBlock paragraph && InlineText.Plain(paragraph.Content).Length <= MaxItemLength)),
        _ => false,
    });

    private static string Cell(IReadOnlyList<Block> blocks, MarkdownWriter writer, bool compact)
    {
        string text = compact || FitsOnLine(blocks)
            ? Line(blocks, writer)
            : writer.Blocks(blocks.Select(block => block is HeadingBlock heading
                ? new ParagraphBlock([new StrongInline(heading.Content)])
                : block));
        return text.Length > 0 ? text : ImageNames(blocks);
    }

    private static string Line(IReadOnlyList<Block> blocks, MarkdownWriter writer)
    {
        var result = new StringBuilder();
        foreach (ParagraphBlock paragraph in Paragraphs(blocks))
        {
            string text = writer.Inlines(paragraph.Content);
            if (text.Length == 0)
            {
                continue;
            }

            if (result.Length > 0)
            {
                result.Append(result[^1] is '.' or ':' or ',' or ';' or '!' or '?' ? " " : "; ");
            }

            result.Append(text);
        }

        return result.ToString();
    }

    private static IEnumerable<ParagraphBlock> Paragraphs(IEnumerable<Block> blocks) => blocks.SelectMany(block => block switch
    {
        ParagraphBlock paragraph => [paragraph],
        QuoteBlock quote => Paragraphs(quote.Content),
        ListBlock list => list.Items.SelectMany(item => Paragraphs(item.Content)),
        _ => [],
    });

    /// <summary>A cell that only shows an icon still says something: the name of the file.</summary>
    private static string ImageNames(IReadOnlyList<Block> blocks) => string.Join(", ", BlockTree.Inlines(blocks)
        .OfType<ImageInline>()
        .Select(image => MarkdownWriter.EscapeText(Path.GetFileNameWithoutExtension(image.FileName))));

    private static string Table(Slot[]? header, List<Slot[]> rows)
    {
        int width = header?.Length ?? rows[0].Length;
        var result = new StringBuilder();
        Row(header is null ? Enumerable.Repeat("", width) : header.Select(slot => slot.Text));
        result.Append("\n|").Append(string.Concat(Enumerable.Repeat("---|", width)));
        foreach (Slot[] row in rows)
        {
            result.Append('\n');

            // A title in the middle of the table starts a section.
            Row(IsTitleRow(row) ? row.Select((slot, i) => i == 0 ? Bold(slot.Text) : "") : row.Select(slot => slot.Text));
        }

        return result.ToString();

        void Row(IEnumerable<string> cells)
        {
            result.Append('|');
            foreach (string cell in cells)
            {
                result.Append(cell.Length == 0 ? "" : " " + cell.Replace("|", "\\|")).Append(" |");
            }
        }
    }

    private static string List(Slot[]? header, List<Slot[]> rows)
    {
        // A single column, such as a collapsible changelog, needs neither items nor labels.
        if ((header?.Length ?? rows[0].Length) == 1)
        {
            IEnumerable<string> texts = rows.Select(row => row[0].Text);
            return string.Join("\n\n", header is null ? texts : texts.Prepend(Bold(header[0].Text)));
        }

        var items = new List<string>();
        string[] labels = header is null ? [] : [.. header.Select(slot => WithoutLinks(slot.Text))];
        foreach (Slot[] row in rows)
        {
            if (IsTitleRow(row))
            {
                items.Add("- " + Indent(Bold(row[0].Text), "  "));
                continue;
            }

            var item = new StringBuilder();
            for (int column = 0; column < row.Length; column++)
            {
                string text = row[column].Text;
                if (text.Length == 0)
                {
                    continue;
                }

                if (item.Length == 0)
                {
                    item.Append("- ").Append(Indent(text, "  "));
                    continue;
                }

                string label = column < labels.Length ? labels[column] : "";
                string separator = label.Length == 0 ? "" : StartsBlock(text) ? ":\n    " : ": ";
                item.Append("\n  - ").Append(label).Append(separator).Append(Indent(text, "    "));
            }

            items.Add(item.ToString());
        }

        string list = string.Join('\n', items);
        if (header is null)
        {
            return list;
        }

        // The first header is not a label of any item, and others may have no values: name them all once.
        string columns = "Columns: " + string.Join(", ", header.Select(slot => slot.Text).Where(text => text.Length > 0));
        return list.Length == 0 ? columns : columns + "\n\n" + list;
    }

    private static bool StartsBlock(string text) => BlockStartRegex().IsMatch(text);

    /// <summary>Indents every line but the first; lines already indented by the caller stay as they are.</summary>
    private static string Indent(string text, string indent) =>
        string.Join('\n', text.Split('\n').Select((line, i) => i == 0 || line.Length == 0 ? line : indent + line));

    private static string Bold(string text) =>
        text.StartsWith("**", StringComparison.Ordinal) || text.Contains('\n') ? text : $"**{text}**";

    private static string WithoutLinks(string text) => LinkRegex().Replace(text, "$1");

    [GeneratedRegex(@"^(?:```|[-*>|] |\d+\. |\|)", RegexOptions.CultureInvariant)]
    private static partial Regex BlockStartRegex();

    [GeneratedRegex(@"\[((?:\\.|[^\[\]\\])*)\]\([^()\s]*\)", RegexOptions.CultureInvariant)]
    private static partial Regex LinkRegex();
}
