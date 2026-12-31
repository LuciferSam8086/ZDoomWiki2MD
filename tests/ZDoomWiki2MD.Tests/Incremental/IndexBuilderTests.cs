using System.Globalization;
using System.Text.Json;
using ZDoomWiki2MD.Incremental;
using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD.Tests.Incremental;

public class IndexBuilderTests
{
    private readonly IndexBuilder _builder = new();

    private static ManifestPage[] Pages() =>
    [
        Sample.Page(1, "A_BFGSpray", "wiki/A_BFGSpray.md", description: "Secondary attack.",
            categories: ["Action functions", "BFG"], aliases: ["A BFGSpray", "Spray"]),
        Sample.Page(2, "Odd [x] | (y)\nz", "wiki/Odd [x] (y)<%#?>.md", description: "a | b\r\nc|d",
            categories: ["p|q"], aliases: ["r\ns"]),
        Sample.Page(3, "Zed", "projects/Zed.md", PageType.Project),
    ];

    [Fact]
    public void WritesExactMarkdownLines()
    {
        Assert.Equal(
            "One-line-per-page index of about 3 pages: search it with grep, do not read it whole.\n"
            + "Contents from the ZDoom Wiki, https://zdoom.org/wiki, under the GNU Free Documentation License 1.2 or later.\n"
            + "Columns: - [title](path) | type | categories | aliases | description\n"
            + "\n"
            + "- [Zed](projects/Zed.md) | project |  |  |\n"
            + "- [A_BFGSpray](wiki/A_BFGSpray.md) | article | Action functions, BFG | A BFGSpray, Spray | Secondary attack.\n"
            + "- [Odd \\[x\\] \\| (y) z](wiki/Odd%20[x]%20%28y%29%3C%25%23%3F%3E.md) | article | p/q | r s | a / b c/d\n",
            _builder.BuildMarkdown(Pages()));
    }

    [Fact]
    public void WritesJsonWithRawPathsAndOmitsEmptyFields()
    {
        string json = _builder.BuildJson(Pages());

        Assert.EndsWith("}\n]}\n", json);
        Assert.DoesNotContain('\r', json);
        string[] lines = json.Split('\n');
        Assert.Equal(6, lines.Length);
        Assert.Equal(
            "{\"title\":\"Zed\",\"path\":\"projects/Zed.md\",\"type\":\"project\",\"updated\":\"2024-11-11\"},",
            lines[1]);
        Assert.Equal(
            "{\"title\":\"A_BFGSpray\",\"path\":\"wiki/A_BFGSpray.md\",\"type\":\"article\","
            + "\"categories\":[\"Action functions\",\"BFG\"],\"aliases\":[\"A BFGSpray\",\"Spray\"],"
            + "\"description\":\"Secondary attack.\",\"updated\":\"2024-11-11\"},",
            lines[2]);

        using var document = JsonDocument.Parse(json);
        Assert.Contains("GNU Free Documentation License", document.RootElement.GetProperty("license").GetString());
        Assert.Equal("https://zdoom.org/wiki", document.RootElement.GetProperty("source").GetString());
        Assert.Equal("wiki/Odd [x] (y)<%#?>.md", document.RootElement.GetProperty("pages")[2].GetProperty("path").GetString());
    }

    [Fact]
    public void HandlesNoPages()
    {
        Assert.EndsWith("description\n\n", _builder.BuildMarkdown([]));
        Assert.EndsWith("\"pages\":[]}\n", _builder.BuildJson([]));
    }

    [Fact]
    public void DoesNotDependOnInputOrderOrCulture()
    {
        string markdown = _builder.BuildMarkdown(Pages());
        string json = _builder.BuildJson(Pages());

        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            // Specific cultures are unavailable with InvariantGlobalization: build an unusual one.
            var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            culture.NumberFormat.NegativeSign = "~";
            culture.DateTimeFormat.DateSeparator = "!";
            CultureInfo.CurrentCulture = culture;

            Assert.Equal(markdown, _builder.BuildMarkdown([.. Pages().Reverse()]));
            Assert.Equal(json, _builder.BuildJson([.. Pages().Reverse()]));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
