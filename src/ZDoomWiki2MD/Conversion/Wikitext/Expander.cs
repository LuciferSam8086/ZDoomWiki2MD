using System.Collections.Concurrent;
using System.Text;
using ZDoomWiki2MD.Dump;
using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD.Conversion.Wikitext;

/// <summary>Arguments of a template call, already expanded.</summary>
internal sealed class TemplateArguments
{
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

    public static TemplateArguments Empty { get; } = new();

    public string? this[string name] => _values.GetValueOrDefault(name);

    public void Set(string name, string value) => _values[name] = value;

    /// <summary>First argument that is present and not blank, trimmed.</summary>
    public string? First(params ReadOnlySpan<string> names)
    {
        foreach (string name in names)
        {
            if (_values.TryGetValue(name, out string? value) && !string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return null;
    }
}

/// <summary>Expands templates, transclusions and parser functions. Thread-safe.</summary>
internal sealed class Expander(ITitleIndex titles)
{
    private const int MaxDepth = 40;

    private readonly ConcurrentDictionary<string, IReadOnlyList<PreNode>> _parsed = new(StringComparer.Ordinal);

    public string Expand(PageState state) =>
        Expand(PreprocessorParser.Parse(state.Page.Text, transcluded: false), new Frame(this, state, null, TemplateArguments.Empty, null));

    private static string Expand(IReadOnlyList<PreNode> nodes, Frame frame)
    {
        if (nodes is [PreText only])
        {
            return only.Text;
        }

        var result = new StringBuilder();
        foreach (PreNode node in nodes)
        {
            switch (node)
            {
                case PreText text:
                    result.Append(text.Text);
                    break;
                case PreLiteralTag tag:
                    result.Append(LiteralTags.ToMarker(tag, frame.State));
                    break;
                case PreArgument argument:
                    result.Append(ExpandArgument(argument, frame));
                    break;
                case PreTemplate template:
                    string value = frame.Expander.ExpandTemplate(template, frame);

                    // Block syntax works only at the start of a line, so MediaWiki adds the newline.
                    bool startsBlock = value.StartsWith("{|", StringComparison.Ordinal) || (value.Length > 0 && value[0] is '*' or '#' or ':' or ';');
                    if (startsBlock && result.Length > 0 && result[^1] != '\n')
                    {
                        result.Append('\n');
                    }

                    result.Append(value);
                    break;
            }
        }

        return result.ToString();
    }

    private static string ExpandArgument(PreArgument argument, Frame frame)
    {
        string name = Expand(PartNodes(argument.Parts[0]), frame).Trim();
        if (frame.Arguments[name] is { } value)
        {
            return value;
        }

        return argument.Parts.Count > 1
            ? Expand(PartNodes(argument.Parts[1]), frame)
            : "{{{" + name + "}}}";
    }

    private string ExpandTemplate(PreTemplate template, Frame frame)
    {
        string name = Expand(PartNodes(template.Parts[0]), frame).Trim();
        if (frame.Depth < MaxDepth)
        {
            var call = new FunctionCall(name, template.Parts, nodes => Expand(nodes, frame), frame.State);
            if (ParserFunctions.TryEvaluate(call, out string? result))
            {
                return result;
            }

            foreach (string prefix in (ReadOnlySpan<string>)["msg:", "subst:", "template:"])
            {
                if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    name = name[prefix.Length..].Trim();
                }
            }

            if (ExpandInclusion(name, template, frame) is { } text)
            {
                return text;
            }
        }

        if (IsPlausibleTitle(name))
        {
            frame.State.UnknownTemplates.Add(name);
        }

        var raw = new StringBuilder("{{").Append(name);
        foreach (PrePart part in template.Parts.Skip(1))
        {
            raw.Append('|').Append(Expand(PartNodes(part), frame));
        }

        return raw.Append("}}").ToString();
    }

    private string? ExpandInclusion(string name, PreTemplate template, Frame frame)
    {
        if (name.Length == 0 || name.AsSpan().IndexOfAny("[]{}<>|\n") >= 0)
        {
            return null;
        }

        bool isPage = name[0] == ':';
        string title = WikiTitle.Normalize(isPage ? name : "Template:" + name);

        var arguments = new TemplateArguments();
        int position = 0;
        foreach (PrePart part in template.Parts.Skip(1))
        {
            string value = Expand(part.Value, frame);
            if (part.Name is null)
            {
                position++;
                arguments.Set(position.ToString(System.Globalization.CultureInfo.InvariantCulture), value);
            }
            else
            {
                arguments.Set(Expand(part.Name, frame).Trim(), value.Trim());
            }
        }

        string? GenericExpansion() => Include(title, arguments, frame);
        if (!isPage && NativeTemplates.Find(title["Template:".Length..]) is { } native)
        {
            return native(new NativeCall(arguments, frame.State, GenericExpansion));
        }

        return GenericExpansion();
    }

    private string? Include(string title, TemplateArguments arguments, Frame frame)
    {
        if (frame.IsInside(title))
        {
            return "";
        }

        frame.State.Inclusions.Add(title);
        WikiPage? page = titles.Find(title);
        for (int hops = 0; page is { RedirectTitle: { } target } && hops < 5; hops++)
        {
            title = WikiTitle.Normalize(target);
            frame.State.Inclusions.Add(title);
            page = titles.Find(title);
        }

        if (page is null || page.IsRedirect)
        {
            return null;
        }

        IReadOnlyList<PreNode> nodes = _parsed.GetOrAdd(title, _ => PreprocessorParser.Parse(page.Text, transcluded: true));
        return Expand(nodes, new Frame(this, frame.State, frame, arguments, title));
    }

    private static IReadOnlyList<PreNode> PartNodes(PrePart part) =>
        part.Name is null ? part.Value : [.. part.Name, new PreText("="), .. part.Value];

    private static bool IsPlausibleTitle(string name) =>
        name.Length is > 0 and < 100 && name.AsSpan().IndexOfAny("[]{}<>|\n;\"") < 0;

    private sealed class Frame(Expander expander, PageState state, Frame? parent, TemplateArguments arguments, string? title)
    {
        public Expander Expander { get; } = expander;

        public PageState State { get; } = state;

        public TemplateArguments Arguments { get; } = arguments;

        public int Depth { get; } = parent is null ? 0 : parent.Depth + 1;

        public bool IsInside(string candidate)
        {
            for (Frame? frame = this; frame is not null; frame = frame.Parent)
            {
                if (frame.Title == candidate)
                {
                    return true;
                }
            }

            return false;
        }

        private Frame? Parent { get; } = parent;

        private string? Title { get; } = title;
    }
}
