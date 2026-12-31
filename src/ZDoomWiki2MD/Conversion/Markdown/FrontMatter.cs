using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ZDoomWiki2MD.Conversion.Markdown;

/// <summary>YAML front matter with plain scalars where YAML allows them.</summary>
internal sealed partial class FrontMatter
{
    private readonly StringBuilder _text = new("---\n");

    public FrontMatter Add(string name, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            _text.Append(name).Append(": ").Append(Scalar(value, inList: false)).Append('\n');
        }

        return this;
    }

    public FrontMatter Add(string name, long value)
    {
        _text.Append(name).Append(": ").Append(value.ToString(CultureInfo.InvariantCulture)).Append('\n');
        return this;
    }

    /// <summary>A value known to be a valid plain scalar, such as a date.</summary>
    public FrontMatter AddRaw(string name, string value)
    {
        _text.Append(name).Append(": ").Append(value).Append('\n');
        return this;
    }

    public FrontMatter Add(string name, IReadOnlyList<string> values)
    {
        if (values.Count > 0)
        {
            _text.Append(name).Append(": [").AppendJoin(", ", values.Select(v => Scalar(v, inList: true))).Append("]\n");
        }

        return this;
    }

    public override string ToString() => _text + "---\n";

    private static string Scalar(string value, bool inList)
    {
        bool quote = UnsafeRegex().IsMatch(value) || (inList && value.AsSpan().IndexOfAny(",[]{}") >= 0);
        return quote ? "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"" : value;
    }

    // Leading indicators, ": " and " #", surrounding spaces, and texts that YAML reads as another type.
    [GeneratedRegex(@"^[\s\-?:,\[\]{}#&*!|>'""%@`=.]|:\s|:$|\s#|\s$|[\u0000-\u001F]|^(?:true|false|yes|no|on|off|null|~|[-+]?[\d.][\d._]*(?:e[-+]?\d+)?|0x[\da-f]+|\d{4}-\d\d?-\d\d?.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UnsafeRegex();
}
