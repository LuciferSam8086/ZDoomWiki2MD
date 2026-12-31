using ZDoomWiki2MD.Conversion;
using ZDoomWiki2MD.Dump;
using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD.Tests;

/// <summary>A tiny wiki in memory: converts one page with the real modules.</summary>
internal sealed class Wiki
{
    private readonly List<WikiPage> _pages = [];

    public Wiki Page(string title, string text, string? redirect = null)
    {
        int ns = title.StartsWith("Template:", StringComparison.Ordinal) ? WikiNamespace.Template : WikiNamespace.Main;
        _pages.Add(new WikiPage(_pages.Count + 1, ns, title, redirect, 100 + _pages.Count, DateTimeOffset.UnixEpoch, text));
        return this;
    }

    public Wiki Template(string name, string text) => Page("Template:" + name, text);

    /// <summary>Content of the first page added, after the front matter and the title.</summary>
    public string Body() => Convert().Split("\n---\n", 2)[1].Split('\n', 2)[1].Trim('\n');

    public string Convert()
    {
        (PageAnalysis analysis, EmitContext context) = Analyze();
        return new PageEmitter().Emit(analysis, context);
    }

    public PageFacts Facts() => Analyze().Analysis.Facts;

    /// <summary>Body of a page that contains only this text.</summary>
    public static string Body(string text) => new Wiki().Page("Test page", text).Body();

    public static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "wikitext", name + ".txt"));

    private (PageAnalysis Analysis, EmitContext Context) Analyze()
    {
        var titles = new TitleIndex(_pages);
        var analyzer = new PageAnalyzer(titles);
        WikiPage[] exported = [.. _pages.Where(page => page.IsExported)];
        Dictionary<int, PageAnalysis> analyses = exported.ToDictionary(page => page.Id, analyzer.Analyze);
        var paths = new PathMap(exported.Select(page => (page.Id, page.Title, PageType.Article)));
        var links = new LinkResolver(titles, paths, analyses.ToDictionary(pair => pair.Key, pair => pair.Value.Facts));
        return (analyses[1], new EmitContext(PageType.Article, paths.GetPath(1), [], links));
    }
}
