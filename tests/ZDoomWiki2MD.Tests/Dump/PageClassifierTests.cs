using ZDoomWiki2MD.Dump;
using ZDoomWiki2MD.Model;
using static ZDoomWiki2MD.Tests.Dump.TestPages;

namespace ZDoomWiki2MD.Tests.Dump;

public class PageClassifierTests
{
    private static PageClassifier Create(params WikiPage[] pages) => new(new TitleIndex(pages));

    [Fact]
    public void WadTemplateOrRootCategoryMakesAProject()
    {
        PageClassifier classifier = Create();

        Assert.Equal(PageType.Project, classifier.Classify(true, []));
        Assert.Equal(PageType.Project, classifier.Classify(false, ["zDoom_projects"]));
        Assert.Equal(PageType.Article, classifier.Classify(false, ["Projects", "ZDoom Projects"]));
    }

    [Fact]
    public void DescendantCategoriesAreProjects()
    {
        PageClassifier classifier = Create(
            Category(1, "Abandoned ZDoom Projects", "[[category : ZDoom_projects|Abandoned]]"),
            Category(2, "Old WADs", "text [[Category:abandoned ZDoom Projects]]"));

        Assert.Equal(PageType.Project, classifier.Classify(false, ["Old_WADs"]));
        Assert.Equal(PageType.Project, classifier.Classify(false, ["Other", "Abandoned ZDoom Projects"]));
    }

    [Theory]
    [InlineData("[[:Category:ZDoom projects]]")]
    [InlineData("<!-- [[Category:ZDoom projects]] -->")]
    [InlineData("<!-- [[Category:ZDoom projects]]")]
    [InlineData("<nowiki>[[Category:ZDoom projects]]</nowiki>")]
    public void LinksAndHiddenTextAreNotMemberships(string text)
    {
        PageClassifier classifier = Create(Category(1, "X", text));

        Assert.Equal(PageType.Article, classifier.Classify(false, ["X"]));
    }

    [Fact]
    public void CategoryCycleTerminates()
    {
        PageClassifier classifier = Create(
            Category(1, "A", "[[Category:B]] [[Category:ZDoom projects]]"),
            Category(2, "B", "[[Category:A]]"),
            Category(3, "ZDoom projects", "[[Category:B]]"),
            Category(4, "C", "[[Category:D]]"),
            Category(5, "D", "[[Category:C]]"));

        Assert.Equal(PageType.Project, classifier.Classify(false, ["B"]));
        Assert.Equal(PageType.Article, classifier.Classify(false, ["C"]));
    }

    [Fact]
    public void FollowsCategoryRedirects()
    {
        PageClassifier classifier = Create(
            Category(1, "WIP", "#REDIRECT [[:Category:WADs In Progress]]", "Category:WADs In Progress"),
            Category(2, "WADs In Progress", "[[Category:Projects alias]]"),
            Category(3, "Projects alias", "#REDIRECT [[:Category:ZDoom projects]]", "Category:ZDoom projects"),
            Category(4, "Loop", "#REDIRECT [[:Category:Loop]]", "Category:Loop"));

        Assert.Equal(PageType.Project, classifier.Classify(false, ["WIP"]));
        Assert.Equal(PageType.Article, classifier.Classify(false, ["Loop"]));
    }
}
