namespace ZDoomWiki2MD.Conversion.Wikitext;

internal abstract record PreNode;

internal sealed record PreText(string Text) : PreNode;

/// <summary><c>{{...}}</c>: the first part is the name.</summary>
internal sealed record PreTemplate(IReadOnlyList<PrePart> Parts) : PreNode;

/// <summary><c>{{{name|default}}}</c>.</summary>
internal sealed record PreArgument(IReadOnlyList<PrePart> Parts) : PreNode;

/// <summary>Tag whose content is not wikitext: <c>nowiki</c>, <c>pre</c>, <c>syntaxhighlight</c>, <c>source</c>...</summary>
internal sealed record PreLiteralTag(string Name, string Attributes, string Content) : PreNode;

/// <param name="Name">Null for positional parts.</param>
internal sealed record PrePart(IReadOnlyList<PreNode>? Name, IReadOnlyList<PreNode> Value);
