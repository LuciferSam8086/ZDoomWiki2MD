using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD.Conversion;

/// <summary>
/// First half of a conversion: everything that depends only on the page and on what it includes. Links are
/// not resolved yet, because paths are known only once the type of every page is known.
/// </summary>
public interface IPageAnalyzer
{
    PageAnalysis Analyze(WikiPage page);
}

/// <summary>Second half of a conversion: resolves links and produces the final file content.</summary>
public interface IPageEmitter
{
    string Emit(PageAnalysis analysis, EmitContext context);
}

/// <summary>A link destination as written in the page, before redirects are followed.</summary>
/// <param name="Title">Normalized title.</param>
/// <param name="Fragment">Raw section text, or null.</param>
public sealed record LinkTarget(string Title, string? Fragment)
{
    /// <summary>Single-string form used in the manifest: <c>Title#Fragment</c>.</summary>
    public override string ToString() => Fragment is null ? Title : Title + "#" + Fragment;

    public static LinkTarget Parse(string text)
    {
        int hash = text.IndexOf('#');
        return hash < 0 ? new LinkTarget(text, null) : new LinkTarget(text[..hash], text[(hash + 1)..]);
    }
}

/// <summary>
/// Places of a page that links can point to: wiki section text or element id (normalized by
/// <c>AnchorName.Normalize</c>) → Markdown fragment without <c>#</c>.
/// </summary>
public sealed record PageAnchor(string Name, string Fragment);

/// <summary>The part of an analysis that is stored in the manifest, so that skipped pages need no parsing.</summary>
/// <param name="DisplayTitle">Final <c>title</c> of the page.</param>
/// <param name="Categories">Names without prefix, unique, in ordinal order.</param>
/// <param name="Inclusions">
/// Normalized titles of every template and page read while expanding, also indirectly, missing ones and
/// redirects included. Unique, in ordinal order.
/// </param>
/// <param name="Links">Unique link targets, sorted by <c>ToString()</c> in ordinal order.</param>
/// <param name="Anchors">Unique by name, in document order.</param>
public sealed record PageFacts(
    string DisplayTitle,
    string? Description,
    bool UsesWadTemplate,
    IReadOnlyList<string> Categories,
    IReadOnlyList<string> Inclusions,
    IReadOnlyList<LinkTarget> Links,
    IReadOnlyList<PageAnchor> Anchors);

/// <summary>Result of <see cref="IPageAnalyzer"/>. <see cref="Document"/> is private to the conversion module.</summary>
public sealed record PageAnalysis(WikiPage Page, PageFacts Facts, object Document);

/// <param name="Path">Output path of the page being written, used to build relative links.</param>
/// <param name="Aliases">Final <c>aliases</c>, already sorted.</param>
public sealed record EmitContext(
    PageType Type,
    string Path,
    IReadOnlyList<string> Aliases,
    ILinkResolver Links);

/// <param name="Path">Output path of the destination.</param>
/// <param name="Fragment">Markdown fragment without <c>#</c>, or null.</param>
/// <param name="IsCode">The destination documents an identifier, so its name is shown as inline code.</param>
public sealed record ResolvedLink(string Path, string? Fragment, bool IsCode = false)
{
    public override string ToString() => Fragment is null ? Path : Path + "#" + Fragment;
}

public interface ILinkResolver
{
    /// <summary>
    /// Destination of an internal link, or null if it is not an exported page. An unknown fragment gives a
    /// link to the page itself.
    /// </summary>
    ResolvedLink? Resolve(LinkTarget target);
}
