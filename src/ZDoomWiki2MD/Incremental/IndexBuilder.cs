using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD.Incremental;

public sealed class IndexBuilder : IIndexBuilder
{
    private const string Source = "https://zdoom.org/wiki";
    private const string License =
        "Contents from the ZDoom Wiki, " + Source + ", under the GNU Free Documentation License 1.2 or later.";

    private static readonly IndexJsonContext s_json = new(new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    });

    public string BuildMarkdown(IReadOnlyList<ManifestPage> pages)
    {
        var text = new StringBuilder()
            .Append("One-line-per-page index of about ")
            .Append(pages.Count.ToString(CultureInfo.InvariantCulture))
            .Append(" pages: search it with grep, do not read it whole.\n")
            .Append(License).Append('\n')
            .Append("Columns: - [title](path) | type | categories | aliases | description\n\n");

        foreach (ManifestPage page in Sorted(pages))
        {
            string[] columns =
            [
                "- [" + LinkText(page.Facts.DisplayTitle) + "](" + LinkPath(page.Path) + ")",
                page.Type.ToText(),
                Cell(string.Join(", ", page.Facts.Categories)),
                Cell(string.Join(", ", page.Aliases)),
                Cell(page.Facts.Description ?? ""),
            ];
            text.Append(string.Join(" | ", columns).TrimEnd(' ')).Append('\n');
        }

        return text.ToString();
    }

    public string BuildJson(IReadOnlyList<ManifestPage> pages)
    {
        var json = new StringBuilder("{\"license\":")
            .Append(JsonSerializer.Serialize(License, s_json.String))
            .Append(",\"source\":")
            .Append(JsonSerializer.Serialize(Source, s_json.String))
            .Append(",\"pages\":[");

        if (pages.Count > 0)
        {
            json.Append('\n')
                .AppendJoin(",\n", Sorted(pages).Select(p => JsonSerializer.Serialize(ToEntry(p), s_json.IndexEntry)))
                .Append('\n');
        }

        return json.Append("]}\n").ToString();
    }

    private static IOrderedEnumerable<ManifestPage> Sorted(IReadOnlyList<ManifestPage> pages) =>
        pages.OrderBy(p => p.Path, StringComparer.Ordinal);

    private static IndexEntry ToEntry(ManifestPage page) => new(
        page.Facts.DisplayTitle,
        page.Path,
        page.Type.ToText(),
        page.Facts.Categories.Count == 0 ? null : page.Facts.Categories,
        page.Aliases.Count == 0 ? null : page.Aliases,
        string.IsNullOrEmpty(page.Facts.Description) ? null : page.Facts.Description,
        page.Updated.Length == 0 ? null : page.Updated);

    private static string SingleLine(string text) => text.ReplaceLineEndings(" ");

    private static string Cell(string text) => SingleLine(text).Replace('|', '/');

    private static string LinkText(string title) =>
        SingleLine(title).Replace("[", "\\[").Replace("]", "\\]").Replace("|", "\\|");

    // Only what breaks a Markdown link; '%' first, or the other escapes would be encoded again.
    private static string LinkPath(string path) => path
        .Replace("%", "%25")
        .Replace(" ", "%20")
        .Replace("(", "%28")
        .Replace(")", "%29")
        .Replace("<", "%3C")
        .Replace(">", "%3E")
        .Replace("#", "%23")
        .Replace("?", "%3F");
}

internal sealed record IndexEntry(
    string Title,
    string Path,
    string Type,
    IReadOnlyList<string>? Categories,
    IReadOnlyList<string>? Aliases,
    string? Description,
    string? Updated);

[JsonSerializable(typeof(IndexEntry))]
[JsonSerializable(typeof(string))]
internal sealed partial class IndexJsonContext : JsonSerializerContext;
