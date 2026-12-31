using ZDoomWiki2MD.Conversion;
using ZDoomWiki2MD.Dump;
using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD.Incremental;

/// <summary>State of one exported page at the end of a run.</summary>
/// <param name="Title">Title in the dump; <see cref="PageFacts.DisplayTitle"/> is the one shown.</param>
/// <param name="Updated">Date of the revision, <c>yyyy-MM-dd</c>.</param>
/// <param name="SourceFingerprint">See <see cref="IFingerprinter.ComputeSource"/>.</param>
/// <param name="OutputFingerprint">See <see cref="IFingerprinter.ComputeOutput"/>.</param>
public sealed record ManifestPage(
    int Id,
    string Title,
    string Path,
    PageType Type,
    long Revision,
    string Updated,
    IReadOnlyList<string> Aliases,
    string SourceFingerprint,
    string OutputFingerprint,
    PageFacts Facts);

/// <param name="Pages">Ordered by id.</param>
public sealed record Manifest(int ConverterVersion, IReadOnlyList<ManifestPage> Pages);

public interface IManifestStore
{
    /// <summary>Null if the manifest is missing or unreadable: everything is then converted, nothing is deleted.</summary>
    Manifest? Load(string outputFolder);

    /// <summary>Atomic (temporary file, then rename) and only if the bytes differ. Returns whether it wrote.</summary>
    bool Save(string outputFolder, Manifest manifest);
}

/// <summary>Stable hashes that tell whether something outside the page's own revision changed.</summary>
public interface IFingerprinter
{
    /// <summary>
    /// Covers what the analysis depends on: for every inclusion, whether it exists, its id, revision and
    /// redirect target. If it is unchanged the stored <see cref="PageFacts"/> are still valid.
    /// </summary>
    string ComputeSource(IReadOnlyList<string> inclusions, ITitleIndex titles);

    /// <summary>Covers what the emission depends on: type, path, aliases and the destination of every link.</summary>
    string ComputeOutput(
        PageType type, string path, IReadOnlyList<string> aliases, IReadOnlyList<LinkTarget> links, ILinkResolver resolver);
}

/// <summary>Access to the output folder. Paths are relative to it, with <c>/</c>.</summary>
public interface IOutputStore
{
    bool Exists(string path);

    /// <summary>UTF-8 without BOM, only if the bytes differ. Returns whether it wrote. Thread-safe.</summary>
    bool Write(string path, string content);

    /// <summary>Deletes the file, then its folder and parents if left empty. Returns whether it existed.</summary>
    bool Delete(string path);
}

/// <summary>Contents of <c>index.md</c> and <c>index.json</c>.</summary>
public interface IIndexBuilder
{
    string BuildMarkdown(IReadOnlyList<ManifestPage> pages);

    string BuildJson(IReadOnlyList<ManifestPage> pages);
}
