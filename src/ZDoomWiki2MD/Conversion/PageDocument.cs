using ZDoomWiki2MD.Conversion.Wikitext;

namespace ZDoomWiki2MD.Conversion;

/// <summary>Parsed page, ready to be written once link destinations are known.</summary>
/// <param name="Owner">Line that names the class or struct of a function, or null.</param>
/// <param name="Signature">Function signatures, or null if not recognized with certainty.</param>
/// <param name="ParameterNames">Names in the signature: in the text they are inline code.</param>
/// <param name="Body">Blocks with normalized heading levels, from 2 on.</param>
internal sealed record PageDocument(
    ParagraphBlock? Owner,
    CodeBlock? Signature,
    IReadOnlySet<string> ParameterNames,
    IReadOnlyList<Block> Body);
