namespace ZDoomWiki2MD.Conversion;

public static class AnchorName
{
    /// <summary>Key used to compare a link fragment with a section title or an element id.</summary>
    public static string Normalize(string fragment)
    {
        ArgumentNullException.ThrowIfNull(fragment);
        return string.Join(' ', fragment.Split([' ', '_', '\u00A0', '\t'], StringSplitOptions.RemoveEmptyEntries));
    }
}
