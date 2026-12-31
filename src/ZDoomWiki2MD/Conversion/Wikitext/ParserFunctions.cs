using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD.Conversion.Wikitext;

/// <param name="Head">Expanded first part, for example <c>#if: x</c> or <c>PAGENAME</c>.</param>
/// <param name="Parts">All parts, the first included. They are expanded only when needed.</param>
internal sealed record FunctionCall(
    string Head, IReadOnlyList<PrePart> Parts, Func<IReadOnlyList<PreNode>, string> Expand, PageState State)
{
    /// <summary>Trimmed text of an argument after the first, or "" if absent.</summary>
    public string Argument(int index) => index < Parts.Count ? Raw(Parts[index]).Trim() : "";

    private string Raw(PrePart part) =>
        part.Name is null ? Expand(part.Value) : Expand(part.Name) + "=" + Expand(part.Value);
}

/// <summary>Variables and parser functions used by the wiki.</summary>
internal static class ParserFunctions
{
    public static bool TryEvaluate(FunctionCall call, [NotNullWhen(true)] out string? result)
    {
        result = Variable(call) ?? Function(call);
        return result is not null;
    }

    private static string? Variable(FunctionCall call)
    {
        if (call.Parts.Count > 1)
        {
            return null;
        }

        string title = call.State.Page.Title;
        string name = call.State.Page.Namespace == WikiNamespace.Main ? title : title[(title.IndexOf(':') + 1)..];
        return call.Head switch
        {
            "PAGENAME" => name,
            "PAGENAMEE" => name.Replace(' ', '_'),
            "FULLPAGENAME" => title,
            "FULLPAGENAMEE" => title.Replace(' ', '_'),
            "NAMESPACE" => name.Length == title.Length ? "" : title[..title.IndexOf(':')],
            "SERVER" => "https://zdoom.org",
            "SITENAME" => "ZDoom Wiki",
            "!" => "|",
            "=" => "=",

            // The current date would make the output change at every run.
            "CURRENTDAY" or "CURRENTDAY2" or "CURRENTMONTH" or "CURRENTMONTHNAME" or "CURRENTYEAR" or "CURRENTTIME" => "",
            _ => null,
        };
    }

    private static string? Function(FunctionCall call)
    {
        int colon = call.Head.IndexOf(':');
        if (colon <= 0)
        {
            return null;
        }

        string first = call.Head[(colon + 1)..].Trim();
        switch (call.Head[..colon].ToLowerInvariant())
        {
            case "#if":
                return call.Argument(first.Length > 0 ? 1 : 2);
            case "#ifeq":
                return call.Argument(AreEqual(first, call.Argument(1)) ? 2 : 3);
            case "#ifexpr":
                return call.Argument(ExpressionEvaluator.Evaluate(first) is { } value && value != 0 ? 1 : 2);
            case "#expr":
                return ExpressionEvaluator.Evaluate(first) is { } number
                    ? number.ToString("0.############", CultureInfo.InvariantCulture)
                    : first;
            case "#switch":
                return Switch(first, call);
            case "#sub":
                return Substring(first, call.Argument(1), call.Argument(2));
            case "#pos":
                int position = first.IndexOf(OrSpace(call.Argument(1)), StringComparison.Ordinal);
                return position < 0 ? "" : position.ToString(CultureInfo.InvariantCulture);
            case "#replace":
                return first.Replace(OrSpace(call.Argument(1)), call.Argument(2), StringComparison.Ordinal);
            case "#tag":
                return call.Argument(1);
            case "#icon":
            case "#widget":
                return "";
            case "uc":
                return first.ToUpperInvariant();
            case "lc":
                return first.ToLowerInvariant();
            case "ucfirst":
                return first.Length == 0 ? "" : char.ToUpperInvariant(first[0]) + first[1..];
            case "lcfirst":
                return first.Length == 0 ? "" : char.ToLowerInvariant(first[0]) + first[1..];
            case "localurl":
            case "fullurl":
                return "https://zdoom.org/wiki/" + first.Replace(' ', '_');
            case "displaytitle":
                call.State.DisplayTitle = first;
                return "";
            case "defaultsort":
                return "";
            default:
                return null;
        }
    }

    /// <summary>These functions ignore surrounding spaces, so a blank argument means one space.</summary>
    private static string OrSpace(string text) => text.Length == 0 ? " " : text;

    private static string Switch(string value, FunctionCall call)
    {
        bool matched = false;
        string? fallback = null;
        for (int i = 1; i < call.Parts.Count; i++)
        {
            PrePart part = call.Parts[i];
            if (part.Name is null)
            {
                string label = call.Expand(part.Value).Trim();
                matched |= AreEqual(label, value);

                // A last part without "=" is the default.
                if (i == call.Parts.Count - 1)
                {
                    return label;
                }
            }
            else
            {
                string label = call.Expand(part.Name).Trim();
                if (matched || AreEqual(label, value))
                {
                    return call.Expand(part.Value).Trim();
                }

                if (label == "#default")
                {
                    fallback = call.Expand(part.Value).Trim();
                }
            }
        }

        return fallback ?? "";
    }

    private static bool AreEqual(string a, string b) =>
        a == b || (double.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out double x)
            && double.TryParse(b, NumberStyles.Float, CultureInfo.InvariantCulture, out double y) && x == y);

    private static string Substring(string text, string startText, string lengthText)
    {
        _ = int.TryParse(startText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int start);
        _ = int.TryParse(lengthText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int length);
        start = Math.Clamp(start < 0 ? text.Length + start : start, 0, text.Length);
        int end = length switch
        {
            0 => text.Length,
            < 0 => Math.Max(start, text.Length + length),
            _ => Math.Min(text.Length, start + length),
        };
        return text[start..end];
    }
}
