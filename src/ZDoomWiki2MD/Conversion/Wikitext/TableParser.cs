using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ZDoomWiki2MD.Conversion.Wikitext;

/// <summary>Parses <c>{|</c> tables. Cell attributes are dropped, apart from the spans.</summary>
internal static partial class TableParser
{
    private const int MaxSpan = 100;

    /// <param name="lines">From the <c>{|</c> line (without indentation) to the line before <c>|}</c>.</param>
    /// <param name="parseCell">Parses the content of a cell, nested tables included.</param>
    /// <param name="parseInline">Parses a caption.</param>
    /// <returns>
    /// Normally one <see cref="TableBlock"/>; the content itself for tables used only for layout.
    /// </returns>
    public static IReadOnlyList<Block> Parse(
        IReadOnlyList<string> lines,
        Func<string, IReadOnlyList<Block>> parseCell,
        Func<string, IReadOnlyList<Inline>> parseInline)
    {
        var reader = new Reader(parseCell, parseInline);
        foreach (string line in lines.Skip(1))
        {
            reader.Read(line);
        }

        return reader.Finish();
    }

    private sealed class Reader(Func<string, IReadOnlyList<Block>> parseCell, Func<string, IReadOnlyList<Inline>> parseInline)
    {
        private readonly List<TableRow> _rows = [];
        private readonly List<TableCell> _cells = [];
        private readonly StringBuilder _preamble = new();
        private StringBuilder? _cell;
        private StringBuilder? _caption;
        private bool _header;
        private int _columnSpan;
        private int _rowSpan;
        private int _depth;

        public void Read(string line)
        {
            string trimmed = line.TrimStart();
            if (_depth > 0)
            {
                // Lines of a nested table belong to the current cell, whatever they look like.
                _cell!.Append('\n').Append(line);
                if (NestedStartRegex().IsMatch(line))
                {
                    _depth++;
                }
                else if (trimmed.StartsWith("|}", StringComparison.Ordinal))
                {
                    _depth--;
                }
            }
            else if (NestedStartRegex().IsMatch(line))
            {
                if (_cell is null)
                {
                    Open(header: false, "");
                }

                _cell!.Append('\n').Append(line);
                _depth = 1;
            }
            else if (trimmed.StartsWith("|+", StringComparison.Ordinal))
            {
                EndCell();
                _caption = new StringBuilder(SplitAttributes(trimmed[2..]).Content.Trim());
            }
            else if (trimmed.StartsWith("|-", StringComparison.Ordinal))
            {
                EndRow();
            }
            else if (trimmed.StartsWith("|}", StringComparison.Ordinal))
            {
                EndCell();
            }
            else if (trimmed.StartsWith('|') || trimmed.StartsWith('!'))
            {
                bool header = trimmed[0] == '!';
                foreach (string segment in SplitCells(trimmed[1..], header))
                {
                    Open(header, segment);
                }
            }
            else if (_cell is not null)
            {
                _cell.Append('\n').Append(line);
            }
            else if (_caption is not null && _rows.Count == 0)
            {
                _caption.Append(' ').Append(trimmed);
            }
            else
            {
                _preamble.Append(line).Append('\n');
            }
        }

        private void Open(bool header, string segment)
        {
            EndCell();
            (string attributes, string content) = SplitAttributes(segment);
            _header = header;
            _columnSpan = Span(ColumnSpanRegex(), attributes);
            _rowSpan = Span(RowSpanRegex(), attributes);
            _cell = new StringBuilder(content.Trim());
        }

        private void EndCell()
        {
            if (_cell is null)
            {
                return;
            }

            string text = _cell.ToString();
            _cell = null;

            // Right after the cell marker, list, heading and rule characters are plain text for MediaWiki.
            int newline = text.IndexOf('\n');
            bool continuesList = newline >= 0 && text.StartsWith('*') && text[(newline + 1)..].StartsWith('*');
            if (BlockStartRegex().IsMatch(text) && !continuesList)
            {
                text = "<span></span>" + text;
            }

            _cells.Add(new TableCell(_header, _columnSpan, _rowSpan, parseCell(text)));
        }

        private void EndRow()
        {
            EndCell();
            if (_cells.Count > 0)
            {
                _rows.Add(new TableRow([.. _cells]));
                _cells.Clear();
            }
        }

        public IReadOnlyList<Block> Finish()
        {
            EndRow();
            var result = new List<Block>();
            if (_preamble.ToString().Trim().Length > 0)
            {
                result.AddRange(parseCell(_preamble.ToString()));
            }

            IReadOnlyList<Inline> caption = _caption is null ? [] : parseInline(_caption.ToString().Trim());
            if (_rows.Count > 0 && !IsLayout(_rows))
            {
                result.Add(new TableBlock(caption, _rows));
                return result;
            }

            if (caption.Count > 0)
            {
                result.Add(new ParagraphBlock(caption));
            }

            result.AddRange(_rows.SelectMany(row => row.Cells).SelectMany(cell => cell.Content));
            return result;
        }

        private static bool IsLayout(List<TableRow> rows) =>
            rows is [var row]
            && (row.Cells.Count == 1
                || row.Cells.All(cell => !cell.IsHeader && cell.Content.All(IsColumnContent)));

        /// <summary>Blocks that make sense one after the other. A bold line is the title of a column.</summary>
        private static bool IsColumnContent(Block block) =>
            block is not ParagraphBlock paragraph || paragraph.Content is [StrongInline];
    }

    /// <summary>Splits at <c>||</c> (and <c>!!</c> in header lines) outside links.</summary>
    private static IEnumerable<string> SplitCells(string text, bool header)
    {
        int depth = 0;
        int start = 0;
        for (int i = 0; i < text.Length - 1; i++)
        {
            string pair = text.Substring(i, 2);
            if (pair == "[[")
            {
                depth++;
                i++;
            }
            else if (pair == "]]")
            {
                depth = Math.Max(0, depth - 1);
                i++;
            }
            else if (depth == 0 && (pair == "||" || (header && pair == "!!")))
            {
                yield return text[start..i];
                start = i + 2;
                i++;
            }
        }

        yield return text[start..];
    }

    /// <summary>The text before the first pipe is dropped only if it reads as HTML attributes.</summary>
    private static (string Attributes, string Content) SplitAttributes(string segment)
    {
        int pipe = segment.IndexOf('|');
        return pipe >= 0 && AttributesRegex().IsMatch(segment[..pipe])
            ? (segment[..pipe], segment[(pipe + 1)..])
            : ("", segment);
    }

    private static int Span(Regex regex, string attributes) =>
        regex.Match(attributes) is { Success: true } match && int.TryParse(match.Groups[1].Value, CultureInfo.InvariantCulture, out int span)
            ? Math.Clamp(span, 1, MaxSpan)
            : 1;

    [GeneratedRegex(@"^\s*:*\s*\{\|", RegexOptions.CultureInvariant)]
    private static partial Regex NestedStartRegex();

    [GeneratedRegex(@"^(?:[*#:;]|=.*=\s*(?:\n|$)|-{4})", RegexOptions.CultureInvariant)]
    private static partial Regex BlockStartRegex();

    [GeneratedRegex(@"^\s*(?>(?:[\w:-]+\s*=\s*(?:""[^""]*""?|'[^']*'?|[^\s""'=|]+)|(?:nowrap|unsortable|td|th)\b|[;""'])\s*)*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AttributesRegex();

    [GeneratedRegex(@"\bcolspan\s*=\s*[""']?\s*(\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ColumnSpanRegex();

    [GeneratedRegex(@"\browspan\s*=\s*[""']?\s*(\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RowSpanRegex();
}
