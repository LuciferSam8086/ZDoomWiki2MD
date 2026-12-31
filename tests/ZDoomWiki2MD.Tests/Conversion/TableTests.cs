namespace ZDoomWiki2MD.Tests.Conversion;

public sealed class TableTests
{
    private static string Body(params string[] lines) => Wiki.Body(string.Join('\n', lines));

    private static string Lines(params string[] lines) => string.Join('\n', lines);

    [Fact]
    public void SimpleTableWithHeaderLineAndAttributes() => Assert.Equal(
        Lines("| Type | Conversion | Trigger |", "|---|---|---|", "| 336:Line_Mirror | Line_Mirror () | |"),
        new Wiki()
            .Page("Test page", Wiki.Fixture("table-simple-line-mirror").Replace("{{icon|ZDoom}} ", ""))
            .Template("Prettytable", "class=\"wikitable\" style=\"font-size: 95%;\"")
            .Body());

    [Fact]
    public void RowsWithCellAttributesAndEmptyHeader() => Assert.Equal(
        Lines("| | |", "|---|---|", "| a | b |", "| c | d |"),
        Body("{| class=\"wikitable\"", "|- style=\"x\"", "|align=center| a || style=\"width: 10em; | b", "|-", "|-", "| c", "| d", "|}"));

    [Fact]
    public void PipeInLinkOrTextIsNotAnAttributeSeparator() => Assert.Equal(
        Lines("| | |", "|---|---|", "| the target | a \\| b |", "| `x \\|\\| y` | \\| |"),
        Body("{|", "|-", "| [[Missing page|the target]] || a | b", "|-", "| <tt><nowiki>x || y</nowiki></tt> || <nowiki>|</nowiki>", "|}"));

    [Fact]
    public void ColumnSpanFillsTheFirstColumnAndShortRowsArePadded() => Assert.Equal(
        Lines("| A | B | C |", "|---|---|---|", "| wide | | z |", "| only | | |"),
        Body("{|", "! A !! B !! C", "|-", "| colspan=\"2\" | wide || z", "|-", "| only", "|}"));

    [Fact]
    public void RowSpanRepeatsTheValueAndLinksItOnce() => Assert.Equal(
        Lines("| Game | Name |", "|---|---|", "| [Doom](Doom.md) | a |", "| Doom | b |"),
        new Wiki()
            .Page("Test page", Lines("{|", "! Game !! Name", "|-", "| rowspan=\"2\" | [[Doom]] || a", "|-", "| b", "|}"))
            .Page("Doom", "A game.")
            .Body());

    [Fact]
    public void FullWidthFirstHeaderIsATitle() => Assert.Equal(
        Lines("**Caption**", "", "**Title**", "", "| K | V |", "|---|---|", "| a | 1 |", "| **Section** | |", "| b | 2 |"),
        Body("{|", "|+ style=\"x\" | Caption", "! colspan=2 | Title", "|-", "! K !! V", "|-", "| a || 1", "|-", "! colspan=2 | Section", "|-", "| b || 2", "|}"));

    [Fact]
    public void EmptyRowsAndColumnsAreDropped() => Assert.Equal(
        Lines("| A | C |", "|---|---|", "| 1 | 3 |"),
        Body("{|", "! A !! !! C", "|-", "| || ||", "|-", "| 1 || || 3", "|}"));

    [Fact]
    public void ParagraphsAndShortListsOfACellAreJoined() => Assert.Equal(
        Lines("| Name | Notes |", "|---|---|", "| x | First. one; two |"),
        Body("{|", "! Name !! Notes", "|-", "| x", "| First.", "*one", "*two", "|}"));

    [Theory]
    [InlineData(";")]
    [InlineData("#1")]
    [InlineData("*")]
    [InlineData("----")]
    public void BlockCharactersRightAfterTheMarkerAreText(string value) => Assert.Contains(
        "| " + value,
        Body("{|", "! A !! B", "|-", "| " + value + " || x", "|}").Split('\n')[2]);

    [Fact]
    public void ImageWithoutCaptionIsNamed() => Assert.Equal(
        Lines("| Game | Name |", "|---|---|", "| MiniDoomLogoIcon | Doom |"),
        Body("{|", "! Game !! Name", "|-", "| [[File:MiniDoomLogoIcon.png|link=]] || Doom", "|}"));

    [Fact]
    public void CellsWithCodeBecomeAList() => Assert.Equal(
        Lines(
            "Columns: Name, Example, Notes",
            "",
            "- first",
            "  - Example:",
            "    ```",
            "    a = 1;",
            "",
            "    b = 2;",
            "    ```",
            "  - Notes: text"),
        Body("{|", "! Name !! Example !! Notes", "|-", "| first", "|", " a = 1;", " ", " b = 2;", "| text", "|}")
            .Replace("```zscript", "```"));

    [Fact]
    public void NestedTableStaysInsideItsCell() => Assert.Equal(
        Lines("- outer", "  - | | |", "    |---|---|", "    | in | ner |", "- next"),
        Body("{|", "|-", "| outer", "|", "{|", "|-", "| in || ner", "|}", "|-", "| next", "|}"));

    [Fact]
    public void SingleColumnWithCodeKeepsItsContentAsBlocks() => Assert.Equal(
        Lines("**Example**", "", "```", "a = 1;", "```"),
        Body("{|", "! Example", "|-", "|", " a = 1;", "|}").Replace("```zscript", "```"));

    [Fact]
    public void StrayCellTagNameBeforeTheAttributesIsDropped() => Assert.Contains(
        "| Repeat | |",
        Body("{|", "! A !! B", "|-", "|td bgcolor=\"#ddd\" colspan=\"2\"|Repeat", "|}"));

    [Fact]
    public void SingleCellIsUnwrapped() => Assert.Equal(
        "Just text.\n\nAfter.",
        Body("{| style=\"float:right\"", "|", "Just text.", "|}", "After."));

    [Fact]
    public void RowOfListsIsUnwrapped() => Assert.Equal(
        Lines("- a", "- b", "", "- c"),
        Body("{|", "|-", "|", "*a", "*b", "| valign=top |", "*c", "|}").Replace("- b\n- c", "- b\n\n- c"));

    [Fact]
    public void HtmlTableIsParsedToo() => Assert.Equal(
        Lines("| A | B |", "|---|---|", "| 1 | 2 |"),
        Body("<table border=1>", "<tr><th>A</th><th>B</th></tr>", "<tr><td>1</td><td>2</td></tr>", "</table>"));

    [Fact]
    public void RowSpanOfTheIwadTableKeepsEveryGameOnItsRow()
    {
        string body = Wiki.Body(Wiki.Fixture("table-rowspan-iwad"));
        string[] rows = [.. body.Split('\n').Where(line => line.StartsWith('|'))];

        Assert.StartsWith("| Game | Name | File name | File aliases | Notes and download links |", body);
        Assert.Equal(5, rows.Length);
        Assert.All(rows[2..], row => Assert.StartsWith("| MiniDoomLogoIcon | ", row));
        Assert.All(rows[2..], row => Assert.Contains("Includes Ultimate Doom, Doom II, and Final Doom |", row));
    }

    [Fact]
    public void FullWidthDataRowStaysPlain() => Assert.Equal(
        Lines(
            "## Vertex information",
            "",
            "| | | |",
            "|---|---|---|",
            "| DWORD | `OrgVerts` | Number of vertices used from the VERTEXES lump |",
            "| DWORD | `NewVerts` | Number of additional vertices that follow |",
            "| Repeat `NewVerts` times: | | |",
            "| FIXED | *X* | X-Coordinate |",
            "| FIXED | *Y* | Y-Coordinate |"),
        new Wiki()
            .Page("Test page", Wiki.Fixture("table-colspan-node"))
            .Template("Prettytable", "class=\"wikitable\"")
            .Body());

    [Fact]
    public void RowsWrittenWithPipeTemplatesAreParsed()
    {
        string body = new Wiki()
            .Page("Test page", Wiki.Fixture("table-pipe-templates-acs-actor-properties"))
            .Template("!", "|")
            .Body();

        Assert.Contains("APROP_{{Property\\|ActiveSound}}", body.Replace("`", ""));
    }
}
