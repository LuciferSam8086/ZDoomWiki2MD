namespace ZDoomWiki2MD.Tests.Conversion;

public class PageTests
{
    [Fact]
    public void WholePageMatchesTheReferenceFormat()
    {
        string page = new Wiki()
            .Page("A Test", "{{DISPLAYTITLE:A_Test}}\n{{doomwiki|A_Test}}\n\n'''{{class|Actor}}'''\n\nvoid '''A_Test'''(class<Actor> ''type'' = \"X\", int ''count'' = 1)\n\n==Usage==\nDoes a \"test\": really, e.g. here. Then ''count'' is used by [[A_Test]] and {{class|Actor}}.\n[[Category:B, c]][[Category:A]]")
            .Page("Classes:Actor", "x")
            .Template("Class", "[[Classes:{{{1}}}|{{{1}}}]]")
            .Convert();

        Assert.Equal(
            """
            ---
            title: A_Test
            type: article
            description: "Does a \"test\": really, e.g. here."
            categories: [A, "B, c"]
            source: https://zdoom.org/wiki/A_Test
            revision: 100
            updated: 1970-01-01
            ---
            # A_Test

            Class: [`Actor`](Classes/Actor.md)

            ```zscript
            void A_Test(class<Actor> type = "X", int count = 1)
            ```

            ## Usage

            Does a "test": really, e.g. here. Then `count` is used by `A_Test` and `Actor`.

            See also on the Doom Wiki: [A_Test](https://doomwiki.org/wiki/A_Test)

            """.ReplaceLineEndings("\n"),
            page);
    }

    [Theory]
    [InlineData("A TeloSpawnC", "{{DISPLAYTITLE:A_TeloSpawnA}}", "A TeloSpawnC")]
    [InlineData("A Look", "{{DISPLAYTITLE:A_Look}}", "A_Look")]
    [InlineData("Getaspectratio", "{{DISPLAYTITLE:getaspectratio}}", "getaspectratio")]
    [InlineData("Plain", "", "Plain")]
    public void DisplayTitleIsUsedOnlyIfEquivalent(string title, string text, string expected) =>
        Assert.Equal(expected, new Wiki().Page(title, text).Facts().DisplayTitle);

    [Theory]
    [InlineData("'''A_Test'''\n\n(no parameters)", "A_Test()")]
    [InlineData("{{c|native void '''A_Test'''(int ''a'' {{=}} 0)}}<br>", "native void A_Test(int a = 0)")]
    [InlineData("'''A_Test''' [(int ''a'' [, int ''b'']])]", "A_Test [(int a [, int b]])]")]
    [InlineData("'''12:A_Test (tag, speed)'''", "12:A_Test (tag, speed)")]
    public void SignatureIsRecognized(string text, string expected) =>
        Assert.Contains("```", new Wiki().Page("A Test", text).Body().Split(expected)[0]);

    [Theory]
    [InlineData("A_Test (see below) does something.")]
    [InlineData("void A_Other(int a)")]
    [InlineData("'''A_Test'''")]
    public void OtherTextIsNotASignature(string text) =>
        Assert.DoesNotContain("```", new Wiki().Page("A Test", text).Body());

    [Fact]
    public void QualifiedTitlesHaveASignature() =>
        Assert.StartsWith("```\nbool SetCVar (str cvar)\n```", new Wiki().Page("SetCVar (ACS)", "bool '''SetCVar''' (str ''cvar'')").Body());

    [Theory]
    [InlineData("A quest item. You must bring it to Rowan. Then more.", "A quest item. You must bring it to Rowan.")]
    [InlineData("'''Note:''' not this one here.\n\nThis is the one.", "This is the one.")]
    [InlineData("== Examples ==\nThis is an example.", null)]
    [InlineData("Only a title", null)]
    public void DescriptionIsTheFirstSentence(string text, string? expected) =>
        Assert.Equal(expected, new Wiki().Page("Test page", text).Facts().Description);

    [Fact]
    public void LongDescriptionIsCutAtAWord()
    {
        string description = new Wiki().Page("Test page", string.Concat(Enumerable.Repeat("word ", 60)) + "end.").Facts().Description!;

        Assert.InRange(description.Length, 190, 200);
        Assert.EndsWith("word...", description);
    }
}
