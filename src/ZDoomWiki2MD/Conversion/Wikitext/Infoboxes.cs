namespace ZDoomWiki2MD.Conversion.Wikitext;

/// <summary>Infobox templates as compact <c>key: value</c> wikitext lists.</summary>
internal static class Infoboxes
{
    public static string Actor(NativeCall call) => NativeTemplates.Categories(call);

    public static string Wad(NativeCall call)
    {
        call.State.UsesWadTemplate = true;
        return NativeTemplates.Categories(call);
    }
}
