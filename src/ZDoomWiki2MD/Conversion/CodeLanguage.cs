using System.Text.RegularExpressions;

namespace ZDoomWiki2MD.Conversion;

/// <summary>Chooses the fence language. When in doubt the answer is an empty string.</summary>
internal static partial class CodeLanguage
{
    public const string ZScript = "zscript";
    public const string Decorate = "decorate";
    public const string Acs = "acs";

    /// <param name="tagLanguage">Value of <c>lang</c>: the wiki uses <c>csharp</c> for ZScript.</param>
    /// <param name="heading">Nearest heading above the code.</param>
    public static string Detect(string code, string? tagLanguage, string heading)
    {
        if (tagLanguage is not (null or "csharp" or "cs" or "charp" or "c" or "cpp" or "c++" or "java" or "text"))
        {
            return tagLanguage;
        }

        if (AcsRegex().IsMatch(code))
        {
            return Acs;
        }

        if (ZScriptRegex().IsMatch(code))
        {
            return ZScript;
        }

        if (DecorateActorRegex().IsMatch(code))
        {
            return Decorate;
        }

        if (tagLanguage is "csharp" or "cs" or "charp")
        {
            return ZScript;
        }

        if (StateLineRegex().Match(code) is { Success: true } state)
        {
            return state.Groups["end"].Length > 0 ? ZScript : Decorate;
        }

        if (tagLanguage is null && heading.Contains("definition", StringComparison.OrdinalIgnoreCase))
        {
            return heading.Contains("ZScript", StringComparison.OrdinalIgnoreCase) ? ZScript
                : heading.Contains("DECORATE", StringComparison.OrdinalIgnoreCase) ? Decorate
                : "";
        }

        return "";
    }

    [GeneratedRegex(@"^\s*(?:script\s+(?:""[^""\n]*""|\w+)\s*(?:\(|open\b|enter\b|death\b|respawn\b|unloading\b|lightning\b|disconnect\b|return\b|net\b|clientside\b)|#include\s+""zcommon\.acs""|#library\b|function\s+(?:int|void|str|bool|fixed)\s+\w+\s*\()", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex AcsRegex();

    [GeneratedRegex(@"^\s*(?:(?:mixin|extend)\s+(?:class|struct)\s+\w+|(?:class|struct)\s+\w+[^;\n]*$|version\s+""\d|(?:clearscope|override|virtual|virtualscope|static|action|private|protected|native|ui|play)\s+(?:\w+\s+)*[\w<>,\s]+\([^\n]*|let\s+\w+\s*=|Default\s*(?:\{|$)|\w+\s*=\s*new\s*\()", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex ZScriptRegex();

    [GeneratedRegex(@"^\s*actor\s+[""\w]+(?:\s*:\s*[""\w]+)?(?:\s+replaces\s+[""\w]+)?(?:\s+\d+)?(?:\s+native)?\s*(?:\{|//|$)", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex DecorateActorRegex();

    [GeneratedRegex(@"^\s*(?:""[^""\s]{4}""|[A-Z0-9_\-#]{4})\s+(?:""[^""\s]+""|[A-Z\[\]\\#]+)\s+(?:-?\d+|random\s*\([^)\n]*\))(?:\s+[A-Za-z][^\n;]*|\s*)(?<end>;)?[ \t]*(?://[^\n]*)?$", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex StateLineRegex();
}
