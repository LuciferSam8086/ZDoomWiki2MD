using ZDoomWiki2MD.Conversion;
using ZDoomWiki2MD.Dump;
using ZDoomWiki2MD.Incremental;
using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD.Tests.Incremental;

internal sealed class TempFolder : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("zdw-test-").FullName;

    public string File(string relative) => System.IO.Path.Combine(Path, relative);

    public void Dispose() => Directory.Delete(Path, recursive: true);
}

internal sealed class FakeTitles(params WikiPage[] pages) : ITitleIndex
{
    public IReadOnlyList<WikiPage> Pages => pages;

    public WikiPage? Find(string title) => pages.FirstOrDefault(p => p.Title == title);

    public WikiPage? Resolve(string title, out string? redirectFragment) => throw new NotSupportedException();

    public IReadOnlyList<string> GetRedirectTitles(int pageId) => throw new NotSupportedException();
}

internal sealed class FakeLinks(Dictionary<string, ResolvedLink> links) : ILinkResolver
{
    public ResolvedLink? Resolve(LinkTarget target) => links.GetValueOrDefault(target.ToString());
}

internal static class Sample
{
    public static ManifestPage Page(
        int id = 1,
        string title = "A BFGSpray",
        string path = "wiki/A_BFGSpray.md",
        PageType type = PageType.Article,
        string? description = null,
        string[]? categories = null,
        string[]? aliases = null) =>
        new(id, title, path, type, 10, "2024-11-11", aliases ?? [], "src", "out",
            new PageFacts(title, description, false, categories ?? [], [], [], []));
}
