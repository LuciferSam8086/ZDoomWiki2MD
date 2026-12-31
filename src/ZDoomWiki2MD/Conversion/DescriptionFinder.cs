using System.Text.RegularExpressions;
using ZDoomWiki2MD.Conversion.Wikitext;

namespace ZDoomWiki2MD.Conversion;

/// <summary>Extracts the first descriptive sentence of a page.</summary>
internal static partial class DescriptionFinder
{
    private const int MaxLength = 200;

    public static string? Find(IEnumerable<Block> blocks)
    {
        bool skipped = false;
        foreach (Block block in blocks)
        {
            if (block is HeadingBlock heading)
            {
                skipped = OtherSectionRegex().IsMatch(InlineText.Plain(heading.Content));
            }
            else if (!skipped && block is ParagraphBlock paragraph && Sentence(paragraph) is { } sentence)
            {
                return sentence;
            }
        }

        return null;
    }

    private static string? Sentence(ParagraphBlock paragraph)
    {
        string text = SignatureFinder.Collapse(InlineText.Plain(paragraph.Content));
        if (NotDescriptiveRegex().IsMatch(text))
        {
            return null;
        }

        Match end = SentenceEndRegex().Match(text);
        if (!end.Success && !text.EndsWith(':'))
        {
            return null;
        }

        string sentence = end.Success ? text[..(end.Index + end.Length)] : text;

        // "A quest item." alone says too little: goes on with the next sentence.
        while (sentence.Count(c => c == ' ') < 3)
        {
            end = end.NextMatch();
            if (!end.Success)
            {
                return null;
            }

            sentence = text[..(end.Index + end.Length)];
        }

        if (sentence.Length > MaxLength)
        {
            int cut = sentence.LastIndexOf(' ', MaxLength - 3);
            sentence = sentence[..(cut > 0 ? cut : MaxLength - 3)].TrimEnd(',', ';', ':', ' ') + "...";
        }

        return sentence;
    }

    [GeneratedRegex(@"^(?:examples?|see also|external links?|.*definition|parameters|references|links|return value)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OtherSectionRegex();

    [GeneratedRegex(@"^(?:note\b|warning\b|classes:|see also|image:|\(|for more information)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NotDescriptiveRegex();

    [GeneratedRegex(@"(?<!\b(?:e\.g|i\.e|etc|vs|v|ver|no|approx|Mr|Dr|St|[A-Z]))[.!?][""')\]]*(?=\s|$)", RegexOptions.CultureInvariant)]
    private static partial Regex SentenceEndRegex();
}
