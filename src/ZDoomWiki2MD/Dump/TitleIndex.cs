using System.Text.RegularExpressions;
using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD.Dump;

/// <summary>Title lookups and redirect resolution. Immutable after construction, so thread-safe.</summary>
public sealed partial class TitleIndex : ITitleIndex
{
    private readonly Dictionary<string, WikiPage> _byTitle = new(StringComparer.Ordinal);
    private readonly Dictionary<int, List<string>> _redirects = [];

    public TitleIndex(IReadOnlyList<WikiPage> pages)
    {
        ArgumentNullException.ThrowIfNull(pages);

        Pages = [.. pages.OrderBy(p => p.Id)];
        foreach (WikiPage page in Pages)
        {
            _byTitle.TryAdd(WikiTitle.Normalize(page.Title), page);
        }

        foreach (WikiPage page in Pages)
        {
            if (!page.IsRedirect || Resolve(page.Title, out _) is not { } target)
            {
                continue;
            }

            if (!_redirects.TryGetValue(target.Id, out List<string>? titles))
            {
                _redirects.Add(target.Id, titles = []);
            }

            titles.Add(page.Title);
        }

        foreach (List<string> titles in _redirects.Values)
        {
            titles.Sort(StringComparer.Ordinal);
        }
    }

    public IReadOnlyList<WikiPage> Pages { get; }

    public WikiPage? Find(string title) => _byTitle.GetValueOrDefault(WikiTitle.Normalize(title));

    public WikiPage? Resolve(string title, out string? redirectFragment)
    {
        redirectFragment = null;
        string? fragment = null;
        HashSet<int>? visited = null;
        WikiPage? page = Find(title);

        while (page is { RedirectTitle: { } target })
        {
            if (!(visited ??= []).Add(page.Id))
            {
                return null;
            }

            fragment = ParseFragment(page.Text) ?? fragment;
            page = Find(target);
        }

        if (page is not null)
        {
            redirectFragment = fragment;
        }

        return page;
    }

    public IReadOnlyList<string> GetRedirectTitles(int pageId) =>
        _redirects.TryGetValue(pageId, out List<string>? titles) ? titles : [];

    private static string? ParseFragment(string wikitext)
    {
        Match match = RedirectRegex().Match(wikitext);
        if (!match.Success)
        {
            return null;
        }

        string target = match.Groups["target"].Value;
        int hash = target.IndexOf('#');
        string fragment = hash < 0 ? "" : target[(hash + 1)..].Trim();
        return fragment.Length == 0 ? null : fragment;
    }

    [GeneratedRegex(
        @"^\s*#redirect\s*:?\s*\[\[(?<target>[^\]\|\n]*)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RedirectRegex();
}
