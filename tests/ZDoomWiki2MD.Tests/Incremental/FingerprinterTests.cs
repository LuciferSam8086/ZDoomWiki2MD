using ZDoomWiki2MD.Conversion;
using ZDoomWiki2MD.Incremental;
using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD.Tests.Incremental;

public class FingerprinterTests
{
    private readonly Fingerprinter _fingerprinter = new();

    private static WikiPage Template(int id = 5, long revision = 50, string? redirect = null, string text = "x") =>
        new(id, WikiNamespace.Template, "Template:C", redirect, revision, DateTimeOffset.UnixEpoch, text);

    private string Source(string[] inclusions, params WikiPage[] pages) =>
        _fingerprinter.ComputeSource(inclusions, new FakeTitles(pages));

    private string Output(
        PageType type = PageType.Article,
        string path = "wiki/A.md",
        string[]? aliases = null,
        string[]? links = null,
        ResolvedLink? destination = null) =>
        _fingerprinter.ComputeOutput(
            type,
            path,
            aliases ?? ["B"],
            [.. (links ?? ["C#d"]).Select(LinkTarget.Parse)],
            new FakeLinks(destination is null ? [] : new() { ["C#d"] = destination }));

    [Fact]
    public void SourceIsStable()
    {
        string hash = Source(["Template:C", "Template:Missing"], Template());

        Assert.Equal("874b903221afdf9671f4704c9385ed30", hash);
        // Text is not an input: any edit gives a new revision.
        Assert.Equal(hash, Source(["Template:C", "Template:Missing"], Template(text: "y")));
    }

    [Fact]
    public void SourceChangesWithEveryInput()
    {
        string[] hashes =
        [
            Source(["Template:C"], Template()),
            Source(["Template:C"]),
            Source(["Template:C"], Template(id: 6)),
            Source(["Template:C"], Template(revision: 51)),
            Source(["Template:C"], Template(redirect: "Template:D")),
            Source(["Template:C"], Template(redirect: "Template:E")),
            Source(["Template:C"], Template(redirect: "")),
            Source(["Template:D"]),
            Source(["Template:C", "Template:D"], Template()),
            Source([]),
        ];

        Assert.Equal(hashes.Length, hashes.Distinct().Count());
    }

    [Fact]
    public void OutputIsStable()
    {
        string hash = Output(destination: new ResolvedLink("wiki/C.md", "d"));

        Assert.Equal("409dff1222b143c5bb424e58be9de044", hash);
        Assert.Equal(hash, Output(destination: new ResolvedLink("wiki/C.md", "d")));
    }

    [Fact]
    public void OutputChangesWithEveryInput()
    {
        string[] hashes =
        [
            Output(),
            Output(type: PageType.Project),
            Output(path: "wiki/a.md"),
            Output(aliases: []),
            Output(aliases: ["E"]),
            Output(links: []),
            Output(links: ["C"]),
            Output(destination: new ResolvedLink("wiki/C.md", null)),
            Output(destination: new ResolvedLink("wiki/C.md", "d")),
            Output(destination: new ResolvedLink("wiki/D.md", "d")),
            Output(destination: new ResolvedLink("wiki/C.md", "d", IsCode: true)),
            Output(destination: new ResolvedLink("none", null)),
        ];

        Assert.Equal(hashes.Length, hashes.Distinct().Count());
    }

    [Fact]
    public void EncodingIsUnambiguous()
    {
        Assert.NotEqual(Source(["ab", "c"]), Source(["a", "bc"]));
        Assert.NotEqual(Output(aliases: ["ab", "c"]), Output(aliases: ["a", "bc"]));
        Assert.NotEqual(Output(aliases: ["C"], links: []), Output(aliases: [], links: ["C"]));
        Assert.NotEqual(
            Output(destination: new ResolvedLink("wiki/C.md#d", null)),
            Output(destination: new ResolvedLink("wiki/C.md", "d")));
    }
}
