using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD.Dump;

/// <summary>Title lookups over the relevant pages of a dump. Any spelling accepted by the wiki is valid input.</summary>
public interface ITitleIndex
{
    /// <summary>Relevant pages (redirects included), ordered by id.</summary>
    IReadOnlyList<WikiPage> Pages { get; }

    /// <summary>Page with exactly this title, which may be a redirect.</summary>
    WikiPage? Find(string title);

    /// <summary>
    /// Like <see cref="Find"/>, but follows redirect chains. Null if the title or a link of the chain is
    /// missing, or if the chain is a cycle.
    /// </summary>
    /// <param name="title">Title without fragment.</param>
    /// <param name="redirectFragment">
    /// Raw section text of the last redirect in the chain that has one, as in
    /// <c>#REDIRECT [[Editing tools#Level editors]]</c>. It exists only in the redirect's wikitext.
    /// </param>
    WikiPage? Resolve(string title, out string? redirectFragment);

    /// <summary>Titles of all redirects that finally lead to the page, in ordinal order.</summary>
    IReadOnlyList<string> GetRedirectTitles(int pageId);
}

/// <summary>Classifies a page from its explicit signals.</summary>
public interface IPageClassifier
{
    /// <param name="usesWadTemplate">The page uses <c>{{wad}}</c>.</param>
    /// <param name="categories">Category names without the <c>Category:</c> prefix.</param>
    PageType Classify(bool usesWadTemplate, IEnumerable<string> categories);
}

/// <summary>Unique and deterministic page id → output path map.</summary>
public interface IPathMap
{
    /// <summary>Path relative to the output folder, always with <c>/</c>: <c>wiki/Classes/DoomImp.md</c>.</summary>
    string GetPath(int pageId);
}
