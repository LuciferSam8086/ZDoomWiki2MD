namespace ZDoomWiki2MD.Tests.Conversion;

/// <summary>One group per pitfall listed in CLAUDE.md. Fixtures are real fragments of the dump.</summary>
public class WikitextTests
{
    private const string Class = "<includeonly>[[Classes:{{ucfirst:{{{1|Actor}}}}}|{{{2|{{{1|Actor}}}}}}]]</includeonly><noinclude>Docs {{Class|X}}</noinclude>";
    private const string Property = "<noinclude>Docs</noinclude><includeonly>[[actor properties#{{{1}}}|{{{2|{{{1}}}}}}]]</includeonly>";

    [Fact]
    public void IndentedCodeIsOneBlockWithTemplatesReducedToText()
    {
        string body = new Wiki()
            .Page("Test page", Wiki.Fixture("leading-space-code-templates"))
            .Template("Class", Class)
            .Template("Property", Property)
            .Body();

        Assert.StartsWith("```zscript\nclass FloatingStimpack : Health\n{\n Default\n {\n  Tag \"Floating Stimpack\";\n  Inventory.Amount 10; //Give", body);
        Assert.Equal(2, body.Split("```").Length - 1);
    }

    [Fact]
    public void BlankLinesInsideIndentedCodeDoNotSplitIt()
    {
        string body = Wiki.Body("Before.\n int a;\n \n '''int''' b; // [[Link|text]]\nAfter.");

        Assert.Equal("Before.\n\n```\nint a;\n\nint b; // text\n```\n\nAfter.", body);
    }

    [Theory]
    [InlineData("<syntaxhighlight lang=\"csharp\">\nint x = 1;\n</syntaxhighlight>", "zscript")]
    [InlineData("<syntaxhighlight lang=\"csharp>\nint x = 1;\n</syntaxhighlight>", "zscript")]
    [InlineData("<syntaxhighlight lang=\"c\">\nscript 1 ENTER\n{\n}\n</syntaxhighlight>", "acs")]
    [InlineData("<syntaxhighlight lang=\"glsl\">\nvec4 x;\n</syntaxhighlight>", "glsl")]
    [InlineData("<syntaxhighlight lang=\"csharp\">\nvoid F()\n{\n  Actor originator = self;\n}\n</syntaxhighlight>", "zscript")]
    [InlineData(" ACTOR Imp2 : DoomImp replaces DoomImp 3001\n {\n }", "decorate")]
    [InlineData("  TROO AB 10 A_Look\n  Loop", "decorate")]
    [InlineData("  TROO AB 10 A_Look;\n  Loop;", "zscript")]
    [InlineData(" name = value", "")]
    public void CodeLanguageComesFromContent(string text, string language) =>
        Assert.StartsWith("```" + language + "\n", Wiki.Body(text));

    [Fact]
    public void HighlightedCodeIsUntouched()
    {
        const string Code = "\tif (a < b && c['x'] == '''q''') // {{x}} [[y]] &amp;\n\t\treturn;";

        Assert.Equal("```zscript\n" + Code + "\n```", Wiki.Body("<syntaxhighlight lang=\"csharp\">\n" + Code + "\n</syntaxhighlight>"));
    }

    [Fact]
    public void PlaceholdersAreNotHtml()
    {
        Assert.Equal(
            "Use `give <item>` or \\<actor> now, with <u>-like".Replace("<u>-like", "text."),
            Wiki.Body("Use <code>give <item></code> or <actor> now, <u>with</u> <span style=\"x\">text</span>."));
        Assert.Contains("`<pointer>.bFLAGNAME = <true/false>`", Wiki.Body(Wiki.Fixture("fake-html-code-pointer")));
    }

    [Fact]
    public void NowikiAndPreAreLiteral()
    {
        Assert.Equal("Write {{wad}} and ''x'' \\*here\\*.", Wiki.Body("Write <nowiki>{{wad}} and ''x''</nowiki> *here*."));
        Assert.Equal("```\n[[a]] <b> '''c'''\n```", Wiki.Body("<pre>\n[[a]] &lt;b> '''c'''\n</pre>"));
    }

    [Fact]
    public void NestedTemplatesAndConditionsExpand()
    {
        var wiki = new Wiki()
            .Page("Test page", "{{Outer|{{Inner|a}}|x=1}} {{Outer|b}}")
            .Template("Outer", "{{#if:{{{x|}}}|{{{1}}}!|{{#switch:{{{1}}}|a=A|b|c=BC|#default=D}}}}")
            .Template("Inner", "<{{uc:{{{1}}}}}>");

        Assert.Equal("\\<A>! BC", wiki.Body());
    }

    [Fact]
    public void UnknownTemplateStaysAsText() => Assert.Equal("See {{Nothing|a}}.", Wiki.Body("See {{Nothing|a}}."));

    [Fact]
    public void TemplatesAssignCategories()
    {
        var facts = new Wiki()
            .Page("A FastChase", Wiki.Fixture("category-codepointer-a-fastchase"))
            .Template("Codepointer", "<includeonly>{{DISPLAYTITLE:{{#replace:{{PAGENAME}}| |_}}}}{{#if:{{{1|}}}|[[Category:Decorate {{{1}}} functions]]}}</includeonly>")
            .Facts();

        Assert.Equal("A_FastChase", facts.DisplayTitle);
        Assert.Contains("Decorate Monster AI functions", facts.Categories);
        Assert.Contains("Template:Codepointer", facts.Inclusions);
    }

    [Fact]
    public void TransclusionRespectsInclusionTags()
    {
        var wiki = new Wiki()
            .Page("Test page", "{{:Part}}\n\n{{: Other }}")
            .Page("Part", "<noinclude>Hidden.</noinclude>Shown.<includeonly> Too.</includeonly>")
            .Page("Other", "Out <onlyinclude>In {{{1|default}}}</onlyinclude> out");

        Assert.Equal("Shown. Too.\n\nIn default", wiki.Body());
        Assert.Equal(["Other", "Part"], wiki.Facts().Inclusions);
        Assert.Equal("Hidden.Shown.", new Wiki().Page("Part", "<noinclude>Hidden.</noinclude>Shown.<includeonly> Too.</includeonly>").Body());
    }

    [Fact]
    public void RecursiveInclusionTerminates() => Assert.Equal("a a", Wiki.Body("a {{:Test page}}"));

    [Fact]
    public void LinksIgnoreFirstLetterCaseAndUnderscores()
    {
        var wiki = new Wiki()
            .Page("Test page", "[[floor_Waggle|One]], [[Floor Waggle|two]], [[floor waggle|three]], [[monster]]s, [[Old]].")
            .Page("Floor Waggle", "x")
            .Page("Monster", "x")
            .Page("Old", "#REDIRECT [[Monster]]", "Monster");

        Assert.Equal("[One](Floor_Waggle.md), two, three, [monsters](Monster.md), Old.", wiki.Body());
    }

    [Fact]
    public void FragmentsPointToHeadingsOrVisibleIds()
    {
        var wiki = new Wiki()
            .Page("Classes:A", "[[B#The_second|x]] [[B#MISSILE|MISSILE]] [[B#none|y]] [[#Own part|z]] [[User:C|user]]\n== Own part ==\ntext")
            .Page("B", "== The second ==\n*{{LE|MISSILE}}\n:Text.");

        Assert.StartsWith("[x](../B.md#the-second) [MISSILE](../B.md#MISSILE) [y](../B.md) [z](#own-part) user\n", wiki.Body());
    }

    [Fact]
    public void ParameterAndDescriptionShareOneItem()
    {
        Assert.Equal(
            "- `int flags`: Modifies the function. Combine with `|`:\n  - `A_ONE`: First.\n  - `A_TWO`: Second.\n- `x` (float): Default: 1; Third.",
            Wiki.Body("*{{c|int '''flags'''}}\n: Modifies the function. Combine with <code>|</code>:\n:* '''A_ONE''' — First.\n:* {{c|A_TWO}} - Second.\n\n*'''{{LE|x}}''' (float)\n:Default: 1\n:Third."));
    }

    [Fact]
    public void DefinitionListsBecomeItems() =>
        Assert.StartsWith("- Type 0: The monster will waken and attack the target. If", Wiki.Body(Wiki.Fixture("definition-list-thing-hate")));

    [Fact]
    public void MethodListsAreSearchableCode() =>
        Assert.Equal(
            "- [`void Clear(int left, Color c = (1, 2))`](Clear.md)\n- `tid`: The id.\n- ListMenu: A list. **Note** (see x) here.",
            new Wiki()
                .Page("Test page", "* void '''[[Clear]]'''(int left, [[Color]] c = (1, 2))\n* ''tid'': The id.\n;ListMenu:A list. '''Note''' (see x) here.")
                .Page("Clear", "x")
                .Page("Color", "x")
                .Body());

    [Fact]
    public void HeadingLevelsHaveNoGapsAndEmptySectionsDisappear()
    {
        Assert.Equal(
            "## One\n\ntext\n\n### Deep [x]\n\ntext\n\n## Two\n\ntext",
            Wiki.Body("=One=\ntext\n==== '''Deep''' [x] ====\ntext\n== Empty ==\n=== Empty too ===\n{{Noexamples}}\n= Two =\ntext\n== Last =="));
    }

    [Fact]
    public void EntitiesAreDecoded() =>
        Assert.EndsWith("- 0 — Very Easy\n- 1 — Easy\n- 2 — Normal\n- 3 — Hard\n- 4 — Nightmare!", Wiki.Body(Wiki.Fixture("html-entities-changeskill")));

    [Fact]
    public void BreaksThatOnlyWrapASentenceDisappear() =>
        Assert.Equal(
            "- Meant to replicate the yellow font.\n- One. Two; Three",
            Wiki.Body("* Meant to replicate the<br/>yellow font.\n* One.<br>Two<br>Three"));

    [Fact]
    public void ImagesKeepOnlyTheirCaption()
    {
        Assert.Equal("Image: The '''big''' one.\n\nText.".Replace("'''", "**"), Wiki.Body("[[File:A.png|thumb|200px|The '''big''' one.]][[Image:B.png|link=]]\nText."));
        Assert.Contains("- Image: Like I said... BBQ!", Wiki.Body(Wiki.Fixture("gallery-the-magi")));
    }

    [Fact]
    public void ExternalAndInterwikiLinksAreKept() =>
        Assert.Equal(
            "[here](http://a.b/c_%28d%29), http://e.f/g. [Doom](https://en.wikipedia.org/wiki/Doom_%28series%29)",
            Wiki.Body("[http://a.b/c_(d) here], http://e.f/g. [[wikipedia:Doom (series)|Doom]]"));

    [Fact]
    public void NoticesAreOneQuotedLine()
    {
        Assert.Equal(
            "> Built-in definition, reference only: do not redefine. [Current source](https://github.com/UZDoom/uzdoom/tree/master/wadsrc/static/zscript/a.zs#L2)\n\nText.\n\n> **Warning:** Do not.",
            Wiki.Body("{{ZScriptDefinitionNote|a.zs#L2}}\n{{stub}}\nText.\n{{warning|Do not.}}"));
    }

    [Theory]
    [InlineData("SetState('') now", "SetState('') now")]
    [InlineData("'''Unclosed", "**Unclosed**")]
    [InlineData("''a '''b''' c''", "*a **b** c*")]
    [InlineData("16*64*2 and a * b", "16\\*64\\*2 and a * b")]
    [InlineData("A_Look `x` &amp;lt;", "A_Look \\`x\\` \\&lt;")]
    [InlineData("a[1](2)", "a[1\\](2)")]
    public void InlineMarkupAndEscapes(string text, string expected) => Assert.Equal(expected, Wiki.Body(text));

    [Fact]
    public void HeadingInAnArgumentDoesNotSplitItsName()
    {
        string body = Wiki.Body("{{Infobox|title=New in VKDoom|bgcolor=#fff5f5|\nIntro.\n\n=== Vertex Shaders ===\n\nText.\n}}\nAfter.");

        Assert.Contains("**New in VKDoom:** Intro.", body);
        Assert.Contains("Vertex Shaders", body);
        Assert.Contains("Text.", body);
        Assert.EndsWith("\n\nAfter.", body);
        Assert.Equal("v", new Wiki().Page("Test page", "{{T|\na\n=v}}").Template("T", "{{{a}}}").Body());
    }

    [Fact]
    public void StrayMarkersInTheSourceAreHarmless() => Assert.Equal("a9b", Wiki.Body("a\uE0009\uE001b"));
}
