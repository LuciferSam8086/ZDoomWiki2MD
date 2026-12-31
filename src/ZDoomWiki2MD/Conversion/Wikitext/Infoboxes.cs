using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ZDoomWiki2MD.Conversion.Wikitext;

/// <summary>Infobox templates as compact <c>key: value</c> wikitext lists.</summary>
internal static partial class Infoboxes
{
    private const string ActorNote = "Built-in actor: [[using inheritance|inherit from it]] instead of redefining it.";

    public static string Actor(NativeCall call)
    {
        TemplateArguments arguments = call.Arguments;
        string page = call.State.Page.Title;
        string pageClass = page.StartsWith("Classes:", StringComparison.Ordinal) ? page["Classes:".Length..] : page;
        string className = Value(arguments, "class") ?? pageClass;
        string? name = Value(arguments, "name");

        var list = new StringBuilder();
        Add(list, "Name", name is null || SameName(name, className) ? null : name);
        Add(list, "Type", Value(arguments, "type"));
        Add(list, "Game", Value(arguments, "game"));
        Add(list, "Class", className.AsSpan().IndexOfAny('<', '[') >= 0 ? className : "<tt>" + className + "</tt>");
        Add(list, "DoomEd number", Value(arguments, "doomednum"));
        Add(list, "Spawn ID", Value(arguments, "spawnid"));
        Add(list, "Identifier", Value(arguments, "spawnname"));
        Add(list, "Conversation ID", Value(arguments, "convid"));
        Add(list, "Puzzle item ID", Value(arguments, "puzzid"));

        return $"\n{PageState.QuoteStart}\n{ActorNote}\n{PageState.QuoteEnd}\n{list}{NativeTemplates.Categories(call)}";
    }

    public static string Wad(NativeCall call)
    {
        call.State.UsesWadTemplate = true;
        TemplateArguments arguments = call.Arguments;
        var list = new StringBuilder("\n");

        string? name = Value(arguments, "name");
        Add(list, "Name", name is null || SameName(name, call.State.Page.Title) ? null : name);
        string? authors = Value(arguments, "authors");
        Add(list, authors is null ? "Author" : "Authors", Value(arguments, "author") ?? authors);

        string?[] ports = [Port(Value(arguments, "port")), Port(Value(arguments, "port2"))];
        Add(list, Value(arguments, "port2") is null ? "Port" : "Ports", string.Join(", ", ports.OfType<string>()));
        Add(list, "IWAD", Value(arguments, "iwad"));
        Add(list, "Status", Value(arguments, "status"));
        Add(list, "Type", Value(arguments, "type") is { } type ? TypeName(type) : null);
        Add(list, "Link", Value(arguments, "link"));

        Add(list, "Top 100 WADs of All Time", Value(arguments, "top"));
        Cacoward(list, arguments, "");
        Cacoward(list, arguments, "2");

        return list.Append(NativeTemplates.Categories(call)).ToString();
    }

    private static void Cacoward(StringBuilder list, TemplateArguments arguments, string suffix)
    {
        if (arguments.First("caco" + suffix) is not { } year)
        {
            return;
        }

        string result = arguments.First("ru" + suffix) is null ? "Winner" : "Runner-up";
        string category = Value(arguments, "category" + suffix) is { } found ? $", {found} category" : "";
        Add(list, "Cacoward", $"{result}{category} ({Ordinal(year)} Annual Cacowards)");
    }

    private static string Ordinal(string number)
    {
        if (!int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int value))
        {
            return number;
        }

        string suffix = (value % 100) is >= 11 and <= 13 ? "th" : (value % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
        return number + suffix;
    }

    private static string? Port(string? port) =>
        port is null || port.Equals("Custom", StringComparison.OrdinalIgnoreCase) || port.Contains('[')
            ? port
            : $"[[{port}]]";

    private static string TypeName(string code) => code.ToLowerInvariant() switch
    {
        "m" => "Multi-level",
        "s" => "Single map",
        "r" => "Resource",
        "w" => "Weapon modification",
        "a" => "Allies",
        "d" => "Deathmatch",
        "t" => "Total conversion",
        "g" => "Gameplay mod",
        "p" => "Player class modification",
        _ => code,
    };

    /// <summary>The argument on one line, or null if it says nothing.</summary>
    private static string? Value(TemplateArguments arguments, string name)
    {
        if (arguments.First(name) is not { } raw)
        {
            return null;
        }

        string value = string.Join(", ", raw.Split('\n')
            .Select(line => line.Trim().TrimStart('*', '#', ':', ';').Trim())
            .Where(line => line.Length > 0));

        // An icon alone is not a value.
        bool empty = ImageRegex().Replace(value, "").Trim().Length == 0
            || value.Equals("Unknown", StringComparison.OrdinalIgnoreCase)
            || value.Equals("None", StringComparison.OrdinalIgnoreCase)
            || value.Equals("N/A", StringComparison.OrdinalIgnoreCase);
        return empty ? null : value;
    }

    private static bool SameName(string name, string other) =>
        name.Replace("''", "").Replace('_', ' ').Trim().Equals(other.Replace('_', ' '), StringComparison.OrdinalIgnoreCase);

    private static void Add(StringBuilder list, string label, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            list.Append("* ").Append(label).Append(": ").Append(value).Append('\n');
        }
    }

    [GeneratedRegex(@"\[\[\s*(?:File|Image)\s*:[^\[\]]*\]\]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ImageRegex();
}
