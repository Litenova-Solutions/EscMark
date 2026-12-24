namespace EscMark.Markdown.Syntax;

/// <summary>
/// Declarative lexical feature flags for a programming language grammar.
/// </summary>
[Flags]
internal enum LexicalFeatures : byte
{
    None = 0,
    SlashStarBlockComments = 1 << 0,
    SingleQuoteStrings = 1 << 1,
    BacktickStrings = 1 << 2,
    CaseInsensitiveKeywords = 1 << 3,
}
