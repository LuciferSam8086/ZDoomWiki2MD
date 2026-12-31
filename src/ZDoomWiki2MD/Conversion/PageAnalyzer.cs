using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using ZDoomWiki2MD.Conversion.Markdown;
using ZDoomWiki2MD.Conversion.Wikitext;
using ZDoomWiki2MD.Dump;
using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD.Conversion;

/// <summary>Thread-safe.</summary>
public sealed partial class PageAnalyzer(ITitleIndex titles) : IPageAnalyzer
{
    private readonly Expander _expander = new(titles);
    private readonly ConcurrentDictionary<string, string> _unknownTemplates = new(StringComparer.Ordinal);

    /// <summary>Templates without a definition, left in the text as written → one page that uses them.</summary>
    public IReadOnlyDictionary<string, string> UnknownTemplates => _unknownTemplates;

    public PageAnalysis Analyze(WikiPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        var state = new PageState(page with { Text = PrivateUseRegex().Replace(page.Text, "") });
        string text = _expander.Expand(state);
        foreach (string line in state.Trailer)
        {
            text += "\n\n" + line;
        }

        IReadOnlyList<Block> blocks = new BlockParser(state).Parse(text);
        foreach (string name in state.UnknownTemplates)
        {
            _unknownTemplates.TryAdd(name, page.Title);
        }

        string title = ChooseTitle(page.Title, state.DisplayTitle);
        blocks = Outline.Normalize(blocks, title);
        SignatureFinder.Result found = SignatureFinder.Find(page.Title, Hierarchies.ToLists(blocks), state.Categories);
        IReadOnlyList<Block> body = SetLanguages(found.Rest, "", found.Signature?.Language ?? "");
        var document = new PageDocument(found.Owner, found.Signature, found.ParameterNames, body);

        List<Block> all = [.. (ReadOnlySpan<Block>)(found.Owner is null ? [] : [found.Owner]), .. body];
        return new PageAnalysis(
            page,
            new PageFacts(
                title,
                DescriptionFinder.Find(body),
                state.UsesWadTemplate,
                [.. state.Categories],
                [.. state.Inclusions],
                [.. BlockTree.Inlines(all).OfType<LinkInline>().Select(link => link.Target).Distinct().OrderBy(link => link.ToString(), StringComparer.Ordinal)],
                Outline.FindAnchors(title, all)),
            document);
    }

    /// <summary>The display title counts only as another spelling: some pages copied it from another function.</summary>
    private static string ChooseTitle(string title, string? displayTitle)
    {
        if (displayTitle is null)
        {
            return title;
        }

        string display = InlineText.Plain(new InlineParser(new PageState(new WikiPage(0, 0, title, null, 0, default, ""))).Parse(displayTitle)).Trim();
        return Key(display) == Key(title) ? display : title;

        static string Key(string text) => text.Replace(" ", "").Replace("_", "").ToUpperInvariant();
    }

    private static List<Block> SetLanguages(IReadOnlyList<Block> blocks, string heading, string pageLanguage)
    {
        var result = new List<Block>(blocks.Count);
        foreach (Block block in blocks)
        {
            if (block is HeadingBlock found)
            {
                heading = InlineText.Plain(found.Content);
            }

            result.Add(block switch
            {
                CodeBlock code => WithLanguage(code, heading, pageLanguage),
                QuoteBlock quote => new QuoteBlock(SetLanguages(quote.Content, heading, pageLanguage)),
                ListBlock list => new ListBlock([.. list.Items.Select(item => item with { Content = SetLanguages(item.Content, heading, pageLanguage) })]),
                TableBlock table => table with
                {
                    Rows = [.. table.Rows.Select(row => new TableRow([.. row.Cells.Select(cell => cell with { Content = SetLanguages(cell.Content, heading, pageLanguage) })]))],
                },
                _ => block,
            });
        }

        return result;
    }

    private static CodeBlock WithLanguage(CodeBlock code, string heading, string pageLanguage)
    {
        string language = CodeLanguage.Detect(code.Code, code.TagLanguage, heading);

        // Examples of an ACS function are ACS even when they show a single statement.
        return code with { Language = language.Length == 0 && pageLanguage == CodeLanguage.Acs ? pageLanguage : language };
    }

    [GeneratedRegex(@"[\uE000-\uE003]", RegexOptions.CultureInvariant)]
    private static partial Regex PrivateUseRegex();
}
