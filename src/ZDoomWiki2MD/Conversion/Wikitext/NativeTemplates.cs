using System.Text;
using System.Text.RegularExpressions;

namespace ZDoomWiki2MD.Conversion.Wikitext;

/// <param name="ExpandGeneric">Expands the wiki's own definition, mainly to find the categories it assigns.</param>
internal sealed record NativeCall(TemplateArguments Arguments, PageState State, Func<string?> ExpandGeneric);

/// <summary>
/// Templates whose own definition is mostly graphics. Each handler returns simpler wikitext with the same
/// content. Templates that are not listed use their own definition.
/// </summary>
internal static partial class NativeTemplates
{
    private static readonly Dictionary<string, Func<NativeCall, string>> s_handlers = Create();

    public static Func<NativeCall, string>? Find(string name) => s_handlers.GetValueOrDefault(name);

    private static Dictionary<string, Func<NativeCall, string>> Create()
    {
        var map = new Dictionary<string, Func<NativeCall, string>>(StringComparer.Ordinal)
        {
            ["LE"] = ListEntry,
            ["C"] = call => call.Arguments["1"] is { } code ? "<tt>" + code + "</tt>" : "",
            ["Const"] = call => "<tt>" + (call.Arguments.First("1") ?? "").ToUpperInvariant() + "</tt>",
            ["Color"] = call => call.Arguments["2"] ?? "",
            ["Actor"] = Infoboxes.Actor,
            ["Wad"] = Infoboxes.Wad,

            ["Note"] = call => Quote("Note", Body(call), call),
            ["Tip"] = call => Quote("Tip", Body(call), call),
            ["Warning"] = call => Quote("Warning", Body(call), call),
            ["Infobox"] = call => Quote(call.Arguments.First("title"), call.Arguments.First("1") ?? "", call),
            ["BuiltInFunctionNote"] = call => Quote(null, call.ExpandGeneric() ?? "", call),
            ["ZScriptDefinitionNote"] = DefinitionNote,
            ["DecorateDefinitionNote"] = call => Quote(null, "Legacy DECORATE definition, for archival purposes only: the engine uses the ZScript definition.", call),
            ["ZScriptNote"] = call => Quote(null, "ZScript only.", call),
            ["Gzdoomfeature"] = call => Quote(null, "GZDoom only: not compatible with ZDoom.", call),
            ["STFeature"] = call => Quote(null, "Skulltag only: not compatible with ZDoom.", call),
            ["STClass"] = call => Quote(null, "Skulltag only: this class is not included in ZDoom.", call),
            ["OpenGL"] = call => Quote(null, "Does not work in ZDoom but in " + (call.Arguments.First("1") ?? "its OpenGL source port children") + ".", call),
            ["WarnDeprecated"] = Deprecated,
            ["Deprecated"] = call => "'''(deprecated)'''",

            ["Doomwiki"] = DoomWiki,
            ["Checkbox"] = call => call.Arguments.First("1")?.ToLowerInvariant() switch
            {
                "1" or "true" or "yes" => "☑",
                "0" or "false" or "no" => "☒",
                _ => "☐",
            },
        };

        // Maintenance notices, navigation and page styling.
        foreach (string name in (ReadOnlySpan<string>)
            ["Stub", "Cleanup", "Noexamples", "Desc", "Delete", "Outdated page", "Moreinfo", "TOCright", "CompactTOC",
             "SkulltagColors", "ZandronumColors", "Gradient", "EditingBar", "Clear"])
        {
            map.Add(name, _ => "");
        }

        return map;
    }

    /// <summary>Category links found in the wiki's own definition of the template.</summary>
    internal static string Categories(NativeCall call) =>
        string.Concat(CategoryRegex().Matches(call.ExpandGeneric() ?? "").Select(match => match.Value));

    private static string Body(NativeCall call) => call.Arguments.First("text", "1") ?? "";

    private static string Quote(string? label, string text, NativeCall call)
    {
        string prefix = label is null ? "" : $"'''{label}:''' ";
        return $"\n{PageState.QuoteStart}\n{prefix}{text.Trim()}\n{PageState.QuoteEnd}\n{Categories(call)}";
    }

    private static string ListEntry(NativeCall call)
    {
        var result = new StringBuilder();
        foreach (string name in (ReadOnlySpan<string>)["1", "2", "3"])
        {
            if (call.Arguments.First(name) is { } id)
            {
                result.Append("<span id=\"").Append(id).Append("\"></span>");
            }
        }

        return result.Append("<tt>").Append(call.Arguments.First("1")).Append("</tt>").ToString();
    }

    private static string DefinitionNote(NativeCall call)
    {
        string text = "Built-in definition, reference only: do not redefine.";
        if (call.Arguments.First("1") is { } path)
        {
            text += $" [https://github.com/UZDoom/uzdoom/tree/master/wadsrc/static/zscript/{path} Current source]";
        }

        return $"\n{PageState.QuoteStart}\n{text}\n{PageState.QuoteEnd}\n";
    }

    private static string Deprecated(NativeCall call)
    {
        string text = "'''Deprecated'''";
        if (call.Arguments.First("2") is { } revision)
        {
            text += " since r" + revision;
        }

        text += call.Arguments.First("1") is { } replacement
            ? ": use " + replacement + " instead."
            : ": do not use in new projects.";
        return Quote(null, text, call);
    }

    private static string DoomWiki(NativeCall call)
    {
        var pages = new List<string>();
        string? page = call.Arguments.First("link", "page", "1") ?? call.State.Page.Title;
        pages.Add($"[[Doomwiki:{page}|{call.Arguments.First("name", "page", "2", "1") ?? page}]]");
        foreach (string name in (ReadOnlySpan<string>)["also", "and"])
        {
            if (call.Arguments.First(name) is { } other)
            {
                pages.Add($"[[Doomwiki:{other}|{other}]]");
            }
        }

        call.State.Trailer.Add("See also on the Doom Wiki: " + string.Join(", ", pages));
        return "";
    }

    [GeneratedRegex(@"\[\[\s*Category\s*:[^\[\]\n]+\]\]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CategoryRegex();
}
