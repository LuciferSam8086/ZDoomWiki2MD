namespace ZDoomWiki2MD.Model;

/// <summary>Namespace ids of the wiki that matter to the converter.</summary>
public static class WikiNamespace
{
    public const int Main = 0;
    public const int Template = 10;
    public const int Category = 14;
    public const int Raze = 3000;

    /// <summary>Namespaces kept in memory; every other page of the dump is ignored.</summary>
    public static bool IsRelevant(int ns) => ns is Main or Template or Category or Raze;

    /// <summary>Namespaces whose non-redirect pages become Markdown files.</summary>
    public static bool IsExported(int ns) => ns is Main or Raze;
}

/// <summary>The latest revision of one page.</summary>
/// <param name="Title">Full title as in the dump, namespace prefix included (<c>Template:Class</c>).</param>
/// <param name="RedirectTitle">Value of the <c>&lt;redirect title&gt;</c> element (never has a fragment), or null.</param>
public sealed record WikiPage(
    int Id,
    int Namespace,
    string Title,
    string? RedirectTitle,
    long RevisionId,
    DateTimeOffset Timestamp,
    string Text)
{
    public bool IsRedirect => RedirectTitle is not null;

    public bool IsExported => WikiNamespace.IsExported(Namespace) && !IsRedirect;
}

/// <summary>Computed classification of an exported page.</summary>
public enum PageType
{
    Article,
    Project,
}

public static class PageTypeExtensions
{
    /// <summary>Text used in front matter, indexes and manifest.</summary>
    public static string ToText(this PageType type) => type == PageType.Project ? "project" : "article";

    /// <summary>Top-level output folder.</summary>
    public static string ToFolder(this PageType type) => type == PageType.Project ? "projects" : "wiki";
}
