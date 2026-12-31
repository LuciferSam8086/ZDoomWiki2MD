using System.Text;
using ZDoomWiki2MD.Dump;
using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD.Tests.Dump;

public class DumpReaderTests
{
    private static IReadOnlyList<WikiPage> Read(string xml)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        return DumpReader.Read(stream);
    }

    private static string Dump(string pages, string version = "0.11") =>
        $"""<mediawiki xmlns="http://www.mediawiki.org/xml/export-{version}/" xml:lang="en"><siteinfo><sitename>x</sitename></siteinfo>{pages}</mediawiki>""";

    private static string Page(int id, string title, string revisions, int ns = 0, string extra = "") =>
        $"<page>\n  <title>{title}</title>\n  <ns>{ns}</ns>\n  <id>{id}</id>\n  {extra}{revisions}\n</page>";

    private static string Revision(int id, string timestamp, string text) =>
        $"""<revision><id>{id}</id><parentid>1</parentid><timestamp>{timestamp}</timestamp><contributor><username>u</username><id>999999</id></contributor><model>wikitext</model><text xml:space="preserve">{text}</text><sha1>x</sha1></revision>""";

    [Fact]
    public void ReadsPageAndDecodesEntities()
    {
        WikiPage page = Assert.Single(Read(Dump(Page(7, "A &amp; B", Revision(3, "2024-11-11T10:20:30Z", "  &lt;actor&gt;\n\n x\n")))));

        Assert.Equal((7, 0, "A & B", 3L), (page.Id, page.Namespace, page.Title, page.RevisionId));
        Assert.Equal(new DateTimeOffset(2024, 11, 11, 10, 20, 30, TimeSpan.Zero), page.Timestamp);
        Assert.Equal("  <actor>\n\n x\n", page.Text);
        Assert.False(page.IsRedirect);
    }

    [Fact]
    public void LatestRevisionIsByTimestampNotByOrderOrId()
    {
        string revisions = Revision(10, "2020-01-01T00:00:00Z", "old")
            + Revision(5, "2022-01-01T00:00:00Z", "newest")
            + Revision(20, "2021-01-01T00:00:00Z", "middle");

        WikiPage page = Assert.Single(Read(Dump(Page(1, "P", revisions))));

        Assert.Equal((5L, "newest"), (page.RevisionId, page.Text));
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    public void EqualTimestampsAreDecidedById(int first, int second)
    {
        const string Time = "2020-01-01T00:00:00Z";
        string revisions = Revision(first, Time, "r" + first) + Revision(second, Time, "r" + second);

        Assert.Equal("r2", Assert.Single(Read(Dump(Page(1, "P", revisions)))).Text);
    }

    [Fact]
    public void KeepsRelevantNamespacesOrderedById()
    {
        string revision = Revision(1, "2020-01-01T00:00:00Z", "t");
        string pages = Page(9, "Raze:X", revision, 3000) + Page(2, "User:Y", revision, 2)
            + Page(5, "Template:Z", revision, 10) + Page(3, "Category:C", revision, 14)
            + Page(4, "Talk:P", revision, 1) + Page(1, "P", revision);

        Assert.Equal([1, 3, 5, 9], Read(Dump(pages, "0.10")).Select(p => p.Id));
    }

    [Fact]
    public void ReadsRedirectElement()
    {
        string xml = Dump(Page(1, "P", Revision(1, "2020-01-01T00:00:00Z", "#REDIRECT [[Q#s]]"), extra: "<redirect title=\"Q\" />"));

        Assert.Equal("Q", Assert.Single(Read(xml)).RedirectTitle);
    }

    [Theory]
    [InlineData("<text bytes=\"0\" />")]
    [InlineData("<text deleted=\"deleted\"/>")]
    [InlineData("")]
    public void EmptyOrMissingTextIsAnEmptyString(string text)
    {
        string revision = $"<revision><id>1</id><timestamp>2020-01-01T00:00:00Z</timestamp>{text}</revision>";

        Assert.Equal("", Assert.Single(Read(Dump(Page(1, "P", revision)))).Text);
    }

    [Fact]
    public void TruncatedFileFailsAtAnyPoint()
    {
        string xml = Dump(Page(1, "P", Revision(1, "2020-01-01T00:00:00Z", "text")) + Page(2, "User:Q", Revision(2, "2020-01-01T00:00:00Z", "t"), 2));

        for (int length = 0; length < xml.Length; length += 7)
        {
            Assert.Throws<InvalidDataException>(() => Read(xml[..length]));
        }

        Assert.Throws<InvalidDataException>(() => Read(xml[..^1]));
    }

    [Theory]
    [InlineData("<html></html>")]
    [InlineData("<mediawiki><page><title>P</title><ns>0</ns><id>1</id></page></mediawiki>")]
    [InlineData("<mediawiki><page><title>P</title><ns>x</ns></page></mediawiki>")]
    [InlineData("<mediawiki></mediawiki><mediawiki></mediawiki>")]
    public void InvalidContentFails(string xml) => Assert.Throws<InvalidDataException>(() => Read(xml));
}
