using System.Text.RegularExpressions;
using ZDoomWiki2MD.Conversion.Wikitext;

namespace ZDoomWiki2MD.Conversion;

/// <summary>Finds the signature of a documented function in the text before the first heading.</summary>
internal static partial class SignatureFinder
{
    /// <param name="Rest">Blocks without the recognized ones.</param>
    public sealed record Result(ParagraphBlock? Owner, CodeBlock? Signature, HashSet<string> ParameterNames, List<Block> Rest);

    public static Result Find(string title, IReadOnlyList<Block> blocks, IReadOnlyCollection<string> categories)
    {
        // "SetCVar (ACS)" documents SetCVar.
        string name = QualifierRegex().Replace(title[(title.IndexOf(':') + 1)..], "").Trim().Replace(' ', '_');
        int leadEnd = 0;
        while (leadEnd < blocks.Count && blocks[leadEnd] is not HeadingBlock)
        {
            leadEnd++;
        }

        var used = new HashSet<int>();
        var lines = new List<string>();
        for (int i = 0; i < leadEnd; i++)
        {
            if (blocks[i] is not ParagraphBlock paragraph)
            {
                continue;
            }

            string text = Collapse(InlineText.Plain(paragraph.Content));
            if (text.Equals(name, StringComparison.OrdinalIgnoreCase)
                && i + 1 < leadEnd
                && blocks[i + 1] is ParagraphBlock next
                && NoParametersRegex().Match(Collapse(InlineText.Plain(next.Content))) is { Success: true } none && none.Length == Collapse(InlineText.Plain(next.Content)).Length)
            {
                lines.Add(text + "()");
                used.Add(i);
                used.Add(i + 1);
                i++;
            }
            else if (IsSignature(text, name) || (lines.Count > 0 && used.Contains(i - 1) && IsSignature(text, null)))
            {
                lines.Add(NoParametersRegex().Replace(text, "()"));
                used.Add(i);
            }
        }

        if (lines.Count == 0)
        {
            return new Result(null, null, [], [.. blocks]);
        }

        ParagraphBlock? owner = null;
        for (int i = 0; i < used.Min(); i++)
        {
            if (blocks[i] is ParagraphBlock paragraph && FindOwner(paragraph) is { } link)
            {
                string label = link.Target.Title.StartsWith("Structs:", StringComparison.Ordinal) ? "Struct: " : "Class: ";
                owner = new ParagraphBlock([new TextInline(label), link]);
                used.Add(i);
                break;
            }
        }

        string code = string.Join('\n', lines);
        var parameters = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string line in lines)
        {
            string list = line[(line.IndexOf('(') + 1)..];
            foreach (Match match in ParameterRegex().Matches(list))
            {
                parameters.Add(match.Groups[1].Value);
            }
        }

        return new Result(
            owner,
            new CodeBlock(null, code) { Language = Language(owner, code, categories) },
            parameters,
            [.. blocks.Where((_, index) => !used.Contains(index))]);
    }

    private static string Language(ParagraphBlock? owner, string code, IReadOnlyCollection<string> categories)
    {
        if (char.IsAsciiDigit(code[0]))
        {
            // Action special: "80:ACS_Execute (script, map, ...)" is not code of any language.
            return "";
        }

        if (categories.Any(c => c.StartsWith("ACS ", StringComparison.Ordinal)))
        {
            return CodeLanguage.Acs;
        }

        return owner is not null || categories.Any(c => c.StartsWith("Decorate ", StringComparison.Ordinal) || c.StartsWith("ZScript", StringComparison.Ordinal))
            ? CodeLanguage.ZScript
            : "";
    }

    /// <summary>A complete prototype with a return type, as in the method lists of classes and structs.</summary>
    public static bool IsPrototype(string text) => PrototypeRegex().IsMatch(Collapse(text));

    /// <summary>The paragraph is a function prototype and nothing else.</summary>
    /// <param name="name">Expected function name, or null for any.</param>
    private static bool IsSignature(string text, string? name)
    {
        Match match = SignatureRegex().Match(text);
        if (!match.Success || (name is not null && !match.Groups["name"].Value.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        // The parameter list must close at the end of the paragraph.
        int depth = 0;
        for (int i = match.Groups["list"].Index; i < text.Length; i++)
        {
            depth += text[i] is '(' or '[' ? 1 : text[i] is ')' or ']' ? -1 : 0;
            if (depth == 0)
            {
                if (text[(i + 1)..].Trim() is "" or ";" or "const" or "const;")
                {
                    return true;
                }

                break;
            }
        }

        // Nested optional parameters are often written with one bracket too many or too few.
        return name is not null && UnbalancedEndRegex().IsMatch(text) && !text.Contains(". ", StringComparison.Ordinal);
    }

    private static LinkInline? FindOwner(ParagraphBlock paragraph)
    {
        IReadOnlyList<Inline> content = paragraph.Content;
        while (true)
        {
            Inline[] visible = [.. content.Where(i => i is not TextInline text || !string.IsNullOrWhiteSpace(text.Text))];
            switch (visible)
            {
                case [StrongInline strong]:
                    content = strong.Content;
                    break;
                case [CodeInline code]:
                    content = code.Content;
                    break;
                case [LinkInline link]:
                    return link;
                default:
                    return null;
            }
        }
    }

    internal static string Collapse(string text) => SpacesRegex().Replace(text, " ").Trim();

    [GeneratedRegex(@"^(?:[A-Za-z_][\w<>\[\].]*,?\s+)+[A-Za-z_]\w*\s?\((?:[^()]|\([^()]*\))*\)(?:\s*const)?;?$", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex PrototypeRegex();

    [GeneratedRegex(@"\s+\([^()]*\)$", RegexOptions.CultureInvariant)]
    private static partial Regex QualifierRegex();

    [GeneratedRegex(@"[)\]]\s*;?$", RegexOptions.CultureInvariant)]
    private static partial Regex UnbalancedEndRegex();

    [GeneratedRegex(@"[\s\u00A0]+", RegexOptions.CultureInvariant)]
    private static partial Regex SpacesRegex();

    [GeneratedRegex(@"^(?:\d+:|(?:[A-Za-z_][\w<>\[\].]*(?:\s*,)?\s+)*(?:[A-Za-z_]\w*\.)?)(?<name>[A-Za-z_]\w*)\s*(?<list>\[?\s*\(.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex SignatureRegex();

    [GeneratedRegex(@"\s*\(\s*no parameters?\s*\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NoParametersRegex();

    [GeneratedRegex(@"\b([A-Za-z_]\w*)\s*(?==|,|\)|\[|\]|$)", RegexOptions.CultureInvariant)]
    private static partial Regex ParameterRegex();
}
