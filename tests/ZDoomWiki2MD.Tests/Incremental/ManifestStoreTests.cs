using System.Text;
using ZDoomWiki2MD.Conversion;
using ZDoomWiki2MD.Incremental;
using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD.Tests.Incremental;

public sealed class ManifestStoreTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly ManifestStore _store = new();

    private string ManifestPath => _folder.File("manifest.json");

    public void Dispose() => _folder.Dispose();

    private static ManifestPage Full() => new(
        7, "Classes:DoomImp", "projects/Classes/DoomImp.md", PageType.Project, 5_000_000_000, "2024-11-11",
        ["Imp", "L'imp <é> + 1"], "aaa", "bbb",
        new PageFacts(
            "DoomImp", "A \"brown\" imp.\nSecond line.", true, ["Monsters", "ZDoom projects"], ["Template:Actor"],
            [new LinkTarget("Actor", null), new LinkTarget("Actor flags", "Physics #1"), new LinkTarget("X", "")],
            [new PageAnchor("See also", "see-also"), new PageAnchor("a|b", "ab")]));

    [Fact]
    public void RoundTripsEveryField()
    {
        Assert.True(_store.Save(_folder.Path, new Manifest(3, [Full()])));

        Manifest loaded = _store.Load(_folder.Path)!;

        Assert.Equal(3, loaded.ConverterVersion);
        ManifestPage page = Assert.Single(loaded.Pages);
        ManifestPage expected = Full();
        Assert.Equal(expected.Aliases, page.Aliases);
        Assert.Equal(expected.Facts.Categories, page.Facts.Categories);
        Assert.Equal(expected.Facts.Inclusions, page.Facts.Inclusions);
        Assert.Equal(expected.Facts.Links, page.Facts.Links);
        Assert.Equal(expected.Facts.Anchors, page.Facts.Anchors);
        Assert.Equal(expected, page with { Aliases = expected.Aliases, Facts = expected.Facts });
        Assert.Equal(expected.Facts, page.Facts with
        {
            Categories = expected.Facts.Categories,
            Inclusions = expected.Facts.Inclusions,
            Links = expected.Facts.Links,
            Anchors = expected.Facts.Anchors,
        });
    }

    [Fact]
    public void WritesOnePagePerLineWithoutBomOrNeedlessEscapes()
    {
        _store.Save(_folder.Path, new Manifest(1, [Full(), Sample.Page(id: 2)]));

        byte[] bytes = File.ReadAllBytes(ManifestPath);
        string text = Encoding.UTF8.GetString(bytes);

        Assert.Equal((byte)'{', bytes[0]);
        Assert.DoesNotContain('\r', text);
        Assert.EndsWith("\n]}\n", text);
        string[] lines = text.Split('\n');
        Assert.Equal(5, lines.Length);
        Assert.StartsWith("{\"id\":2,", lines[1]); // ordered by id
        Assert.Contains("\"L'imp <é> + 1\"", lines[2]);
        Assert.Contains("\"type\":\"project\"", lines[2]);
        Assert.Contains("\"Actor flags#Physics #1\"", lines[2]);
        Assert.Contains("\"anchors\":[[\"See also\",\"see-also\"],", lines[2]);
    }

    [Fact]
    public void OmitsNullAndEmptyFieldsAndReadsThemBackAsEmpty()
    {
        _store.Save(_folder.Path, new Manifest(1, [Sample.Page()]));

        string text = File.ReadAllText(ManifestPath);
        foreach (string field in new[] { "aliases", "description", "usesWadTemplate", "categories", "inclusions", "links", "anchors" })
        {
            Assert.DoesNotContain("\"" + field + "\"", text);
        }

        ManifestPage page = Assert.Single(_store.Load(_folder.Path)!.Pages);
        Assert.Null(page.Facts.Description);
        Assert.False(page.Facts.UsesWadTemplate);
        Assert.Empty(page.Aliases);
        Assert.Empty(page.Facts.Categories);
        Assert.Empty(page.Facts.Inclusions);
        Assert.Empty(page.Facts.Links);
        Assert.Empty(page.Facts.Anchors);
    }

    [Fact]
    public void RoundTripsAnEmptyManifest()
    {
        _store.Save(_folder.Path, new Manifest(1, []));

        Assert.Empty(_store.Load(_folder.Path)!.Pages);
    }

    [Fact]
    public void ReturnsNullWhenMissing()
    {
        Assert.Null(_store.Load(_folder.Path));
        Assert.Null(_store.Load(_folder.File("nowhere")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"converterVersion\":1,\"pages\":[")]
    [InlineData("{\"converterVersion\":\"1\"}")]
    [InlineData("{\"converterVersion\":1,\"pages\":[null]}")]
    [InlineData("{\"converterVersion\":1,\"pages\":[{\"id\":1}]}")]
    public void ReturnsNullWhenCorruptOrInvalid(string content)
    {
        File.WriteAllText(ManifestPath, content);

        Assert.Null(_store.Load(_folder.Path));
    }

    [Theory]
    [InlineData("\"type\":\"article\"", "\"type\":\"other\"")]
    [InlineData("\"id\":1,", "")]
    [InlineData("\"outputFingerprint\":\"out\",", "")]
    [InlineData("\"displayTitle\":", "\"aliases\":[null],\"displayTitle\":")]
    [InlineData("\"displayTitle\":", "\"anchors\":[[\"a\"]],\"displayTitle\":")]
    public void ReturnsNullWhenOneFieldIsInvalid(string from, string to)
    {
        _store.Save(_folder.Path, new Manifest(1, [Sample.Page()]));
        string text = File.ReadAllText(ManifestPath);
        Assert.Contains(from, text);
        File.WriteAllText(ManifestPath, text.Replace(from, to));

        Assert.Null(_store.Load(_folder.Path));
    }

    [Fact]
    public void ReturnsAnotherConverterVersionAsIs()
    {
        _store.Save(_folder.Path, new Manifest(999, [Sample.Page()]));

        Assert.Equal(999, _store.Load(_folder.Path)!.ConverterVersion);
    }

    [Fact]
    public void RewritesOnlyWhenBytesDifferAndLeavesNoTemporaryFile()
    {
        var past = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        _store.Save(_folder.Path, new Manifest(1, [Sample.Page()]));
        File.SetLastWriteTimeUtc(ManifestPath, past);

        Assert.False(_store.Save(_folder.Path, new Manifest(1, [Sample.Page()])));
        Assert.Equal(past, File.GetLastWriteTimeUtc(ManifestPath));

        Assert.True(_store.Save(_folder.Path, new Manifest(2, [Sample.Page()])));
        Assert.NotEqual(past, File.GetLastWriteTimeUtc(ManifestPath));
        Assert.Equal([ManifestPath], Directory.GetFileSystemEntries(_folder.Path));
    }

    [Fact]
    public void CreatesTheOutputFolder()
    {
        Assert.True(_store.Save(_folder.File("out"), new Manifest(1, [])));
        Assert.True(File.Exists(_folder.File("out/manifest.json")));
    }
}
