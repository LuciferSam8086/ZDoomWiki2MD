namespace ZDoomWiki2MD.Tests.Conversion;

public sealed class InfoboxTests
{
    private static string Lines(params string[] lines) => string.Join('\n', lines);

    private static Wiki Page(string title, string text) => new Wiki()
        .Page(title, text)
        .Template("Actor", "<includeonly>[[Category:{{{type|Unknown}}}]]</includeonly>")
        .Template("Wad", "box<includeonly>[[Category:Test WADs]]</includeonly>");

    private const string Note = "> Built-in actor: inherit from it instead of redefining it.";

    [Fact]
    public void ActorWithDefaultClass() => Assert.Equal(
        Lines(Note, "", "- Type: Monster", "- Game: Doom", "- Class: `DoomImp`", "- DoomEd number: 3001", "- Spawn ID: 5", "- Identifier: T_IMP"),
        Page("Classes:DoomImp", "{{actor|name=DoomImp|game=Doom|type=Monster|doomednum=3001|spawnid=5|spawnname=T_IMP|convid=N/A|puzzid=|icon=x.png|thingindex=4}}").Body());

    [Fact]
    public void ActorFromTheDump()
    {
        string body = Page("Classes:PowerGhost", Wiki.Fixture("infobox-actor-powerghost")).Body();

        Assert.StartsWith(Lines(Note, "", "- Name: Ghost power", "- Type: Power", "- Class: `PowerGhost`", "", "Classes: "), body);
    }

    [Fact]
    public void ActorAddsTheCategoriesOfTheDefinition() => Assert.Contains(
        "Key", Page("Test page", "{{actor|type=Key|class=RedCard}}").Facts().Categories);

    [Fact]
    public void WadFromTheDump() => Assert.EndsWith(
        Lines("- Author: Nemesis512", "- Status: Abandoned"),
        Page("Barons Rampage", Wiki.Fixture("infobox-wad-barons-rampage").Replace("Baron's Rampage", "Barons Rampage")).Body());

    [Fact]
    public void WadFieldsAndAwards() => Assert.Equal(
        Lines(
            "- Name: Other name",
            "- Authors: A, B",
            "- Ports: GZDoom, Skulltag",
            "- IWAD: Doom2",
            "- Status: Released",
            "- Type: Multi-level",
            "- Top 100 WADs of All Time: 2003",
            "- Cacoward: Winner (21st Annual Cacowards)",
            "- Cacoward: Runner-up, Mordeth category (12th Annual Cacowards)",
            "",
            "Text."),
        Page("Test page", "{{wad\n|name=Other name\n|authors=A, B\n|port=GZDoom\n|port2=Skulltag\n|iwad=Doom2\n|status=Released\n|type=m\n|link=N/A\n|top=2003\n|caco=21\n|caco2=12\n|ru2=1\n|category2=Mordeth\n}}\nText.").Body());

    [Fact]
    public void WadPortsBecomeLinksUnlessCustom()
    {
        Assert.Equal("- Port: Custom", Page("Test page", "{{wad|port=Custom|author=Unknown}}").Body());
        Assert.Equal(
            "- Port: [GZDoom](GZDoom.md)",
            Page("Test page", "{{wad|name=''Test page''|port=GZDoom}}").Page("GZDoom", "A port.").Body());
    }

    [Fact]
    public void WadMarksThePage() => Assert.True(Page("Test page", "{{wad}}").Facts().UsesWadTemplate);
}
