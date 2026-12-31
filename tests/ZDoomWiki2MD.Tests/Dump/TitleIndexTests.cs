using ZDoomWiki2MD.Dump;
using static ZDoomWiki2MD.Tests.Dump.TestPages;

namespace ZDoomWiki2MD.Tests.Dump;

public class TitleIndexTests
{
    [Fact]
    public void FindsAnySpelling()
    {
        var index = new TitleIndex([Page(2, "Actor flags"), Page(1, "A BFGSpray")]);

        Assert.Equal(1, index.Find("a_BFGSpray")?.Id);
        Assert.Equal(2, index.Find(" actor  flags")?.Id);
        Assert.Null(index.Find("Actor Flags"));
        Assert.Equal([1, 2], index.Pages.Select(p => p.Id));
    }

    [Fact]
    public void ResolvesDoubleRedirectAndListsAliases()
    {
        var index = new TitleIndex(
        [
            Page(1, "Editing tools"),
            Page(2, "Level editor", "#REDIRECT [[Editing tools#Level editors]]", "Editing tools"),
            Page(3, "Editor", "#redirect:[[level_editor|text]]", "Level editor"),
        ]);

        Assert.Equal(3, index.Find("Editor")?.Id);
        Assert.Equal(1, index.Resolve("editor", out string? fragment)?.Id);
        Assert.Equal("Level editors", fragment);
        Assert.Equal(["Editor", "Level editor"], index.GetRedirectTitles(1));
        Assert.Empty(index.GetRedirectTitles(2));
    }

    [Theory]
    [InlineData("#REDIRECT [[X#Sec]]", "Sec")]
    [InlineData("#redirect:[[X#A b_c|label]]", "A b_c")]
    [InlineData("\n #Redirect : [[ X # Sec ]]", "Sec")]
    [InlineData("#REDIRECT [[X]] [[Y#no]]", null)]
    [InlineData("#REDIRECT [[X|a#b]]", null)]
    public void ParsesFragment(string text, string? expected)
    {
        var index = new TitleIndex([Page(1, "X"), Page(2, "R", text, "X")]);

        index.Resolve("R", out string? fragment);

        Assert.Equal(expected, fragment);
    }

    [Fact]
    public void CycleAndMissingTargetResolveToNull()
    {
        var index = new TitleIndex(
        [
            Page(1, "A", "#REDIRECT [[B#s]]", "B"),
            Page(2, "B", "#REDIRECT [[A]]", "A"),
            Page(3, "C", "#REDIRECT [[Nowhere#s]]", "Nowhere"),
            Page(4, "D", "#REDIRECT [[D]]", "D"),
        ]);

        foreach (string title in new[] { "A", "C", "D", "Missing" })
        {
            Assert.Null(index.Resolve(title, out string? fragment));
            Assert.Null(fragment);
        }

        Assert.Empty(index.GetRedirectTitles(1));
    }
}
