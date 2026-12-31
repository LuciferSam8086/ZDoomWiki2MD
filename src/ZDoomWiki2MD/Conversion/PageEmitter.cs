using System.Globalization;
using ZDoomWiki2MD.Conversion.Markdown;
using ZDoomWiki2MD.Conversion.Wikitext;

namespace ZDoomWiki2MD.Conversion;

/// <summary>Thread-safe.</summary>
public sealed class PageEmitter : IPageEmitter
{
    public string Emit(PageAnalysis analysis, EmitContext context)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(context);

        var document = (PageDocument)analysis.Document;
        PageFacts facts = analysis.Facts;
        string header = new FrontMatter()
            .Add("title", facts.DisplayTitle)
            .Add("type", context.Type.ToString().ToLowerInvariant())
            .Add("description", facts.Description)
            .Add("aliases", context.Aliases)
            .Add("categories", facts.Categories)
            .Add("source", SourceUrl(analysis.Page.Title))
            .Add("revision", analysis.Page.RevisionId)
            .AddRaw("updated", analysis.Page.Timestamp.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
            .ToString();

        var writer = new MarkdownWriter(context.Path, context.Links, document.ParameterNames);
        List<Block> blocks = [];
        if (document.Owner is not null)
        {
            blocks.Add(document.Owner);
        }

        if (document.Signature is not null)
        {
            blocks.Add(document.Signature);
        }

        blocks.AddRange(document.Body);
        string body = writer.Blocks(blocks);
        return header + "# " + MarkdownWriter.EscapeText(facts.DisplayTitle) + "\n" + (body.Length == 0 ? "" : "\n" + body + "\n");
    }

    private static string SourceUrl(string title) =>
        "https://zdoom.org/wiki/" + Uri.EscapeDataString(title.Replace(' ', '_')).Replace("%3A", ":").Replace("%2F", "/").Replace("%2C", ",");
}
