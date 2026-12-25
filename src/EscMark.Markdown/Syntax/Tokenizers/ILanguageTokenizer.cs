using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Syntax.Tokenizers;

/// <summary>
/// Strategy interface for tokenizing a single line of a specific language family directly into a <see cref="SpanSlabArena"/>.
/// </summary>
internal interface ILanguageTokenizer
{
    /// <summary>
    /// Tokenizes <paramref name="line"/> starting from <paramref name="state"/> into <paramref name="arena"/>
    /// with optional source offset tracking, returning the committed span slice and next lexical state.
    /// </summary>
    HighlightedLine TokenizeLine(ReadOnlyMemory<char> line, SyntaxLineState state, SpanSlabArena arena, int sourceOffsetBase = -1);
}
