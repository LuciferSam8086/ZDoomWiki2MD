using System.Security;
using System.Text;
using ZDoomWiki2MD.Tests.Incremental;

namespace ZDoomWiki2MD.Tests;

public sealed class PipelineTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private sealed record Source(int Id, string Title, long Revision, string Text, string? Redirect = null);

    private static readonly Source[] s_first =
    [
        new(1, "Same", 10, "Unchanged text."),
        new(2, "Edited", 11, "Old text."),
        new(3, "Deleted", 12, "Going away."),
        new(4, "Before", 13, "This page is renamed."),
        new(5, "Linker", 14, "See [[Before]] and [[Later]]."),
        new(6, "User of T", 15, "{{T}}"),
        new(7, "Template:T", 16, "Value 1"),
        new(8, "Map", 17, "{{wad|name=x}}"),
        new(9, "Template:Wad", 18, "[[Category:Mods]]"),
    ];

    private ConversionResult Run(Source[] pages, int version = 1)
    {
        var xml = new StringBuilder("<mediawiki>");
        foreach (Source page in pages)
        {
            int ns = page.Title.StartsWith("Template:", StringComparison.Ordinal) ? 10 : 0;
            string redirect = page.Redirect is null ? "" : $"<redirect title=\"{page.Redirect}\"/>";
            xml.Append($"<page><title>{page.Title}</title><ns>{ns}</ns><id>{page.Id}</id>{redirect}<revision><id>{page.Revision}</id><timestamp>2024-01-02T03:04:05Z</timestamp><text>{SecurityElement.Escape(page.Text)}</text></revision></page>");
        }

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml.Append("</mediawiki>").ToString()));
        return ConversionPipeline.Run(stream, _folder.Path, version);
    }

    private static Source[] With(params Source[] changes) =>
        [.. s_first.Where(page => !changes.Any(change => change.Id == page.Id)).Concat(changes)];

    private string Read(string path) => File.ReadAllText(_folder.File(path));

    private static (int Converted, int Written, int Deleted) Counts(ConversionResult result) =>
        (result.Converted, result.Written, result.Deleted);

    [Fact]
    public void SecondRunDoesNothing()
    {
        Assert.Equal((7, 10, 0), Counts(Run(s_first)));
        Assert.True(File.Exists(_folder.File("projects/Map.md")));

        ConversionResult second = Run(s_first);

        Assert.Equal((0, 0, 0), Counts(second));
        Assert.Equal(7, second.Skipped);
    }

    [Fact]
    public void EditedPageAloneIsConverted()
    {
        Run(s_first);

        Assert.Equal((1, 4, 0), Counts(Run(With(new Source(2, "Edited", 20, "New text here now.")))));
        Assert.Contains("New text here now.", Read("wiki/Edited.md"));
    }

    [Fact]
    public void NewPageAlsoConvertsPagesThatLinkToIt()
    {
        Run(s_first);

        ConversionResult result = Run([.. s_first, new Source(20, "Later", 30, "It is new.")]);

        Assert.Equal(2, result.Converted);
        Assert.Contains("[Later](Later.md)", Read("wiki/Linker.md"));
    }

    [Fact]
    public void DeletedPageLosesItsFile()
    {
        Run(s_first);
        File.WriteAllText(_folder.File("wiki/Mine.md"), "not generated");

        Assert.Equal((0, 3, 1), Counts(Run([.. s_first.Where(page => page.Id != 3)])));
        Assert.False(File.Exists(_folder.File("wiki/Deleted.md")));
        Assert.True(File.Exists(_folder.File("wiki/Mine.md")));
    }

    [Fact]
    public void RenamedPageMovesAndUpdatesLinks()
    {
        Run(s_first);

        ConversionResult result = Run(With(
            new Source(4, "After", 21, "This page is renamed."),
            new Source(21, "Before", 22, "#REDIRECT [[After]]", "After")));

        Assert.Equal((2, 1), (result.Converted, result.Deleted));
        Assert.False(File.Exists(_folder.File("wiki/Before.md")));
        Assert.Contains("aliases: [Before]", Read("wiki/After.md"));
        Assert.Contains("[Before](After.md)", Read("wiki/Linker.md"));
    }

    [Fact]
    public void EditedTemplateConvertsOnlyItsUsers()
    {
        Run(s_first);

        Assert.Equal(1, Run(With(new Source(7, "Template:T", 23, "Value 2"))).Converted);
        Assert.Contains("Value 2", Read("wiki/User_of_T.md"));
    }

    [Fact]
    public void MissingFileIsWrittenAgain()
    {
        Run(s_first);
        File.Delete(_folder.File("wiki/Same.md"));

        Assert.Equal((1, 1, 0), Counts(Run(s_first)));
    }

    [Fact]
    public void NewConverterVersionConvertsAllButWritesOnlyDifferences()
    {
        Run(s_first);

        // Only the manifest, which stores the version.
        Assert.Equal((7, 1, 0), Counts(Run(s_first, version: 2)));
    }

    [Fact]
    public void DumpWithoutPagesIsRejected()
    {
        Run(s_first);

        Assert.Throws<InvalidDataException>(() => Run([]));
        Assert.True(File.Exists(_folder.File("wiki/Same.md")));
    }
}
