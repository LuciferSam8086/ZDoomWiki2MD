using ZDoomWiki2MD.Dump;
using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD.Tests.Dump;

public class PathMapTests
{
    private static string PathOf(string title, PageType type = PageType.Article) =>
        new PathMap([(1, title, type)]).GetPath(1);

    [Theory]
    [InlineData("A BFGSpray", "wiki/A_BFGSpray.md")]
    [InlineData("Classes:DoomImp", "wiki/Classes/DoomImp.md")]
    [InlineData("Structs:PlayerInfo", "wiki/Structs/PlayerInfo.md")]
    [InlineData("CVARs:Configuration", "wiki/CVARs/Configuration.md")]
    [InlineData("CCMDs:give", "wiki/CCMDs/give.md")]
    [InlineData("Raze:Main Page", "wiki/Raze/Main_Page.md")]
    [InlineData("Star Wars: Chibi Rebellion", "wiki/Star_Wars_Chibi_Rebellion.md")]
    [InlineData("Classes: all of them", "wiki/Classes_all_of_them.md")]
    [InlineData("Other:Thing", "wiki/Other_Thing.md")]
    [InlineData("Classes:A/B", "wiki/Classes/A_B.md")]
    [InlineData("a<b>c\"d/e\\f|g?h*i", "wiki/a_b_c_d_e_f_g_h_i.md")]
    [InlineData("..._Tab\there\u0001 ?.", "wiki/Tab_here.md")]
    [InlineData("?", "wiki/page.md")]
    [InlineData("Classes:...", "wiki/Classes/page.md")]
    [InlineData("con", "wiki/con_.md")]
    [InlineData("NUL.txt", "wiki/NUL_.txt.md")]
    [InlineData("Classes:LPT9", "wiki/Classes/LPT9_.md")]
    [InlineData("Console", "wiki/Console.md")]
    public void BuildsPathFromTitle(string title, string expected) => Assert.Equal(expected, PathOf(title));

    [Fact]
    public void ProjectsHaveTheirOwnFolder() =>
        Assert.Equal("projects/Classes/X.md", PathOf("Classes:X", PageType.Project));

    [Theory]
    [InlineData("SHADERS", "Shaders")]
    [InlineData("Getaspectratio", "GetAspectRatio")]
    [InlineData("A RemoveForcefield", "A RemoveForceField")]
    public void CaseOnlyCollisionGetsIdSuffix(string lower, string higher)
    {
        var map = new PathMap([(20, higher, PageType.Article), (10, lower, PageType.Article)]);

        Assert.Equal("wiki/" + lower.Replace(' ', '_') + ".md", map.GetPath(10));
        Assert.Equal("wiki/" + higher.Replace(' ', '_') + "~20.md", map.GetPath(20));
    }

    [Fact]
    public void SuffixedNameNeverClashesWithARealTitle()
    {
        var map = new PathMap(
        [
            (1, "Name", PageType.Article),
            (2, "name", PageType.Article),
            (3, "NAME~2", PageType.Article),
        ]);

        Assert.Equal("wiki/Name.md", map.GetPath(1));
        Assert.Equal("wiki/name~2~2.md", map.GetPath(2));
        Assert.Equal("wiki/NAME~2.md", map.GetPath(3));
    }

    [Fact]
    public void DoesNotDependOnInputOrder()
    {
        (int, string, PageType)[] pages = [(1, "Info", PageType.Article), (2, "INFO", PageType.Article)];
        var forward = new PathMap(pages);
        var backward = new PathMap(pages.Reverse());

        Assert.Equal((forward.GetPath(1), forward.GetPath(2)), (backward.GetPath(1), backward.GetPath(2)));
        Assert.Equal("wiki/INFO~2.md", forward.GetPath(2));
    }
}
