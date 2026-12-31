using System.Text.RegularExpressions;
using ZDoomWiki2MD.Dump;
using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD.Conversion;

/// <summary>Resolves links against the exported pages. Thread-safe.</summary>
public sealed partial class LinkResolver(ITitleIndex titles, IPathMap paths, IReadOnlyDictionary<int, PageFacts> facts) : ILinkResolver
{
    public ResolvedLink? Resolve(LinkTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (titles.Resolve(target.Title, out string? redirectFragment) is not { IsExported: true } page
            || !facts.TryGetValue(page.Id, out PageFacts? found))
        {
            return null;
        }

        string? wanted = target.Fragment ?? redirectFragment;
        string? fragment = wanted is null ? null : FindAnchor(found.Anchors, AnchorName.Normalize(wanted));
        bool isCode = EntityTitleRegex().IsMatch(page.Title)
            || (target.Fragment is null
                ? found.Categories.Any(category => FunctionCategoryRegex().IsMatch(category))
                : EntityListRegex().IsMatch(page.Title));
        return new ResolvedLink(paths.GetPath(page.Id), fragment, isCode);
    }

    private static string? FindAnchor(IReadOnlyList<PageAnchor> anchors, string name) =>
        (anchors.FirstOrDefault(a => a.Name == name)
            ?? anchors.FirstOrDefault(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))?.Fragment;

    [GeneratedRegex("^(?:Classes|Structs):", RegexOptions.CultureInvariant)]
    private static partial Regex EntityTitleRegex();

    /// <summary>Pages that document one identifier per section or list entry.</summary>
    [GeneratedRegex("^(?:Actor flags|Actor properties|CVARs:.*|CCMDs:.*|Command line parameters|Predefined damage types|MAPINFO/.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex EntityListRegex();

    [GeneratedRegex(@"\b(?:functions|specials)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FunctionCategoryRegex();
}
