using System.Collections.Concurrent;
using System.Globalization;
using ZDoomWiki2MD.Conversion;
using ZDoomWiki2MD.Dump;
using ZDoomWiki2MD.Incremental;
using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD;

/// <param name="Skipped">Pages left untouched, without parsing.</param>
/// <param name="Converted">Pages converted again.</param>
/// <param name="Written">Files whose bytes changed, indexes and manifest included.</param>
/// <param name="Deleted">Files of pages deleted or renamed.</param>
public sealed record ConversionResult(
    int Skipped, int Converted, int Written, int Deleted, IReadOnlyDictionary<string, string> UnknownTemplates);

/// <summary>Converts a dump into the output folder, redoing only what changed since the previous run.</summary>
public static class ConversionPipeline
{
    public static ConversionResult Run(Stream dump, string outputFolder, int converterVersion = ConverterVersion.Current)
    {
        var titles = new TitleIndex(DumpReader.Read(dump));
        List<WikiPage> pages = [.. titles.Pages.Where(page => page.IsExported)];
        if (pages.Count == 0)
        {
            // Going on would delete the whole output.
            throw new InvalidDataException("The dump contains no page to export.");
        }

        var manifests = new ManifestStore();
        var fingerprints = new Fingerprinter();
        var analyzer = new PageAnalyzer(titles);
        Manifest? previous = manifests.Load(outputFolder);
        Dictionary<int, ManifestPage> known = previous?.ConverterVersion == converterVersion
            ? previous.Pages.ToDictionary(page => page.Id)
            : [];

        // 1. Facts: from the manifest if the page and everything it includes are unchanged.
        var analyses = new ConcurrentDictionary<int, PageAnalysis>();
        var facts = new ConcurrentDictionary<int, PageFacts>();
        Parallel.ForEach(pages, page =>
        {
            if (known.TryGetValue(page.Id, out ManifestPage? old)
                && old.Revision == page.RevisionId
                && old.Title == page.Title
                && old.SourceFingerprint == fingerprints.ComputeSource(old.Facts.Inclusions, titles))
            {
                facts[page.Id] = old.Facts;
                return;
            }

            PageAnalysis analysis = Analyze(analyzer, page);
            analyses[page.Id] = analysis;
            facts[page.Id] = analysis.Facts;
        });

        // 2. Types and paths need the facts of every page, and links need every path.
        var classifier = new PageClassifier(titles);
        Dictionary<int, PageType> types = pages.ToDictionary(
            page => page.Id,
            page => classifier.Classify(facts[page.Id].UsesWadTemplate, facts[page.Id].Categories));
        var paths = new PathMap(pages.Select(page => (page.Id, page.Title, types[page.Id])));
        var links = new LinkResolver(titles, paths, facts);

        // 3. Conversion of the pages whose content, type, path, aliases or links changed.
        var store = new OutputStore(outputFolder);
        var emitter = new PageEmitter();
        var current = new ManifestPage[pages.Count];
        int converted = 0;
        int written = 0;
        Parallel.For(0, pages.Count, i =>
        {
            WikiPage page = pages[i];
            PageFacts pageFacts = facts[page.Id];
            string path = paths.GetPath(page.Id);
            List<string> aliases = Aliases(page, pageFacts.DisplayTitle, titles);
            string output = fingerprints.ComputeOutput(types[page.Id], path, aliases, pageFacts.Links, links);
            if (!analyses.TryGetValue(page.Id, out PageAnalysis? analysis)
                && known[page.Id] is var old && old.OutputFingerprint == output && store.Exists(path))
            {
                current[i] = old;
                return;
            }

            analysis ??= Analyze(analyzer, page);
            Interlocked.Increment(ref converted);
            if (store.Write(path, emitter.Emit(analysis, new EmitContext(types[page.Id], path, aliases, links))))
            {
                Interlocked.Increment(ref written);
            }

            current[i] = new ManifestPage(
                page.Id,
                page.Title,
                path,
                types[page.Id],
                page.RevisionId,
                page.Timestamp.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                aliases,
                fingerprints.ComputeSource(pageFacts.Inclusions, titles),
                output,
                pageFacts);
        });

        // 4. Obsolete files, indexes, and the manifest last: if anything fails before, the next run repeats it.
        var live = current.Select(page => page.Path).ToHashSet(StringComparer.Ordinal);
        int deleted = previous?.Pages.Count(page => !live.Contains(page.Path) && store.Delete(page.Path)) ?? 0;
        var indexes = new IndexBuilder();
        written += store.Write("index.md", indexes.BuildMarkdown(current)) ? 1 : 0;
        written += store.Write("index.json", indexes.BuildJson(current)) ? 1 : 0;
        written += manifests.Save(outputFolder, new Manifest(converterVersion, current)) ? 1 : 0;
        return new ConversionResult(pages.Count - converted, converted, written, deleted, analyzer.UnknownTemplates);
    }

    private static PageAnalysis Analyze(PageAnalyzer analyzer, WikiPage page)
    {
        try
        {
            return analyzer.Analyze(page);
        }
        catch (Exception e)
        {
            throw new InvalidOperationException($"Cannot convert page '{page.Title}' (id {page.Id}).", e);
        }
    }

    private static List<string> Aliases(WikiPage page, string displayTitle, TitleIndex titles) =>
        [.. titles.GetRedirectTitles(page.Id)
            .Append(page.Title)
            .Where(title => title != displayTitle)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];
}
