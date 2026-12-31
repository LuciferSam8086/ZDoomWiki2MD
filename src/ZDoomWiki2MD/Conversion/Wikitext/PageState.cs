using System.Globalization;
using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD.Conversion.Wikitext;

internal abstract record LiteralItem;

/// <summary>Text to be shown exactly as it is.</summary>
internal sealed record LiteralText(string Text) : LiteralItem;

internal sealed record LiteralCode(string? Language, string Code, bool Inline) : LiteralItem;

/// <summary>
/// What an expansion collects besides its text. Literal content is replaced in the text by a marker, so
/// that no later step can alter it.
/// </summary>
internal sealed class PageState(WikiPage page)
{
    public const char MarkerStart = '\uE000';
    public const char MarkerEnd = '\uE001';

    /// <summary>Alone on a line, they delimit a block quote.</summary>
    public const char QuoteStart = '\uE002';
    public const char QuoteEnd = '\uE003';

    private readonly List<LiteralItem> _literals = [];

    public WikiPage Page { get; } = page;

    public string? DisplayTitle { get; set; }

    public bool UsesWadTemplate { get; set; }

    public SortedSet<string> Inclusions { get; } = new(StringComparer.Ordinal);

    public SortedSet<string> Categories { get; } = new(StringComparer.Ordinal);

    public SortedSet<string> UnknownTemplates { get; } = new(StringComparer.Ordinal);

    /// <summary>Wikitext lines moved to the end of the page, such as links to other wikis.</summary>
    public List<string> Trailer { get; } = [];

    public string AddLiteral(LiteralItem item)
    {
        _literals.Add(item);
        return string.Create(CultureInfo.InvariantCulture, $"{MarkerStart}{_literals.Count - 1}{MarkerEnd}");
    }

    public LiteralItem GetLiteral(string index) => _literals[int.Parse(index, CultureInfo.InvariantCulture)];
}
