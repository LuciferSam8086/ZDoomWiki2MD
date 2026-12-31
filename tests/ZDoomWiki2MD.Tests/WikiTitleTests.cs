using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD.Tests;

public class WikiTitleTests
{
    [Theory]
    [InlineData("a_BFGSpray", "A BFGSpray")]
    [InlineData("A TroopAttack ", "A TroopAttack")]
    [InlineData("classes:DoomImp", "Classes:DoomImp")]
    [InlineData("template: class", "Template:Class")]
    [InlineData(":category:guides", "Category:Guides")]
    [InlineData("image:x.png", "File:X.png")]
    [InlineData("Star Wars: Chibi  Rebellion", "Star Wars: Chibi Rebellion")]
    [InlineData("actor Flags", "Actor Flags")]
    [InlineData(" Thinker virtual functions", "Thinker virtual functions")]
    public void Normalizes(string input, string expected) => Assert.Equal(expected, WikiTitle.Normalize(input));
}
