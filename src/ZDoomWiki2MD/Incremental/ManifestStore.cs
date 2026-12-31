using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using ZDoomWiki2MD.Conversion;
using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD.Incremental;

public sealed class ManifestStore : IManifestStore
{
    public const string FileName = "manifest.json";

    private static readonly ManifestJsonContext s_json = new(new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    });

    public Manifest? Load(string outputFolder)
    {
        try
        {
            byte[] bytes = File.ReadAllBytes(Path.Combine(outputFolder, FileName));
            ManifestDto? dto = JsonSerializer.Deserialize(bytes, s_json.ManifestDto);
            return dto is null ? null : FromDto(dto);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            return null;
        }
    }

    public bool Save(string outputFolder, Manifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);

        byte[] bytes = Encoding.UTF8.GetBytes(Serialize(manifest));
        string path = Path.Combine(outputFolder, FileName);
        if (OutputStore.HasContent(path, bytes))
        {
            return false;
        }

        Directory.CreateDirectory(outputFolder);
        string temporary = path + "." + Path.GetRandomFileName() + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, bytes);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            // No-op after a successful move.
            File.Delete(temporary);
        }

        return true;
    }

    /// <summary>One page per line, so that the differences between two runs stay readable.</summary>
    private static string Serialize(Manifest manifest)
    {
        var json = new StringBuilder("{\"converterVersion\":").Append(manifest.ConverterVersion.ToString(CultureInfo.InvariantCulture));
        if (manifest.Pages.Count > 0)
        {
            json.Append(",\"pages\":[\n");
            json.AppendJoin(",\n", manifest.Pages.OrderBy(p => p.Id).Select(p => JsonSerializer.Serialize(ToDto(p), s_json.ManifestPageDto)));
            json.Append("\n]");
        }

        return json.Append("}\n").ToString();
    }

    private static ManifestPageDto ToDto(ManifestPage page) => new()
    {
        Id = page.Id,
        Title = page.Title,
        Path = page.Path,
        Type = page.Type.ToText(),
        Revision = page.Revision,
        Updated = page.Updated,
        Aliases = NullIfEmpty(page.Aliases),
        SourceFingerprint = page.SourceFingerprint,
        OutputFingerprint = page.OutputFingerprint,
        DisplayTitle = page.Facts.DisplayTitle,
        Description = page.Facts.Description,
        UsesWadTemplate = page.Facts.UsesWadTemplate ? true : null,
        Categories = NullIfEmpty(page.Facts.Categories),
        Inclusions = NullIfEmpty(page.Facts.Inclusions),
        Links = NullIfEmpty([.. page.Facts.Links.Select(l => l.ToString())]),
        Anchors = page.Facts.Anchors.Count == 0 ? null : [.. page.Facts.Anchors.Select(a => new[] { a.Name, a.Fragment })],
    };

    private static string[]? NullIfEmpty(IReadOnlyList<string> list) => list.Count == 0 ? null : [.. list];

    private static Manifest FromDto(ManifestDto dto) => new(
        Required(dto.ConverterVersion),
        [.. (dto.Pages ?? []).Select(FromDto)]);

    private static ManifestPage FromDto(ManifestPageDto? page)
    {
        page = Required(page);
        return new ManifestPage(
            Required(page.Id),
            Required(page.Title),
            Required(page.Path),
            Required(page.Type) switch
            {
                "article" => PageType.Article,
                "project" => PageType.Project,
                _ => throw new InvalidDataException("Unknown page type."),
            },
            Required(page.Revision),
            Required(page.Updated),
            List(page.Aliases),
            Required(page.SourceFingerprint),
            Required(page.OutputFingerprint),
            new PageFacts(
                Required(page.DisplayTitle),
                page.Description,
                page.UsesWadTemplate ?? false,
                List(page.Categories),
                List(page.Inclusions),
                [.. List(page.Links).Select(LinkTarget.Parse)],
                [.. (page.Anchors ?? []).Select(a => a is [{ } name, { } fragment]
                    ? new PageAnchor(name, fragment)
                    : throw new InvalidDataException("Invalid anchor."))]));
    }

    private static string[] List(string[]? list) => list is null ? [] : [.. list.Select(Required)];

    private static T Required<T>(T? value)
        where T : class => value ?? throw new InvalidDataException("Missing value.");

    private static T Required<T>(T? value)
        where T : struct => value ?? throw new InvalidDataException("Missing value.");
}

internal sealed class ManifestDto
{
    public int? ConverterVersion { get; set; }

    public ManifestPageDto[]? Pages { get; set; }
}

internal sealed class ManifestPageDto
{
    public int? Id { get; set; }

    public string? Title { get; set; }

    public string? Path { get; set; }

    public string? Type { get; set; }

    public long? Revision { get; set; }

    public string? Updated { get; set; }

    public string[]? Aliases { get; set; }

    public string? SourceFingerprint { get; set; }

    public string? OutputFingerprint { get; set; }

    public string? DisplayTitle { get; set; }

    public string? Description { get; set; }

    public bool? UsesWadTemplate { get; set; }

    public string[]? Categories { get; set; }

    public string[]? Inclusions { get; set; }

    public string[]? Links { get; set; }

    /// <summary>Pairs of name and fragment.</summary>
    public string[][]? Anchors { get; set; }
}

[JsonSerializable(typeof(ManifestDto))]
[JsonSerializable(typeof(ManifestPageDto))]
internal sealed partial class ManifestJsonContext : JsonSerializerContext;
