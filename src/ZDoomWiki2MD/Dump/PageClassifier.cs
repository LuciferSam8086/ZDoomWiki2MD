using System.Text.RegularExpressions;
using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD.Dump;

/// <summary>
/// Marks a page as a project if it uses <c>{{wad}}</c> or belongs to <c>ZDoom projects</c> or one of its
/// subcategories. Immutable after construction, so thread-safe.
/// </summary>
public sealed partial class PageClassifier : IPageClassifier
{
    private const string Prefix = "Category:";
    private const string RootCategory = "ZDoom projects";

    private readonly ITitleIndex _titles;
    private readonly HashSet<string> _projectCategories = new(StringComparer.Ordinal);

    public PageClassifier(ITitleIndex titles)
    {
        ArgumentNullException.ThrowIfNull(titles);
        _titles = titles;

        var children = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (WikiPage page in titles.Pages)
        {
            if (page.Namespace != WikiNamespace.Category || page.IsRedirect)
            {
                continue;
            }

            string child = Canonical(page.Title[(page.Title.IndexOf(':') + 1)..]);
            string text = IgnoredRegex().Replace(page.Text, " ");
            foreach (Match match in CategoryRegex().Matches(text))
            {
                string parent = Canonical(match.Groups["name"].Value);
                if (!children.TryGetValue(parent, out List<string>? list))
                {
                    children.Add(parent, list = []);
                }

                list.Add(child);
            }
        }

        var pending = new Stack<string>();
        pending.Push(Canonical(RootCategory));
        while (pending.TryPop(out string? category))
        {
            if (_projectCategories.Add(category) && children.TryGetValue(category, out List<string>? list))
            {
                list.ForEach(pending.Push);
            }
        }
    }

    public PageType Classify(bool usesWadTemplate, IEnumerable<string> categories)
    {
        ArgumentNullException.ThrowIfNull(categories);
        return usesWadTemplate || categories.Any(c => _projectCategories.Contains(Canonical(c)))
            ? PageType.Project
            : PageType.Article;
    }

    /// <summary>Normalized category name without prefix, after following category redirects.</summary>
    private string Canonical(string name)
    {
        string title = WikiTitle.Normalize(Prefix + name.Trim(' ', '_'));
        var visited = new HashSet<string>(StringComparer.Ordinal);

        // Not ITitleIndex.Resolve: a category can have members without having a page.
        while (visited.Add(title)
            && _titles.Find(title)?.RedirectTitle is { } target
            && WikiTitle.Normalize(target) is var next
            && next.StartsWith(Prefix, StringComparison.Ordinal))
        {
            title = next;
        }

        return title[Prefix.Length..];
    }

    // One alternation, so that whichever construct opens first hides the other.
    [GeneratedRegex(
        @"<!--.*?(?:-->|\z)|<nowiki>.*?</nowiki>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex IgnoredRegex();

    [GeneratedRegex(
        @"\[\[[\s_]*Category[\s_]*:(?<name>[^\[\]\|#\n]+)(?=\||\]\])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CategoryRegex();
}
