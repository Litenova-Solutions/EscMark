using EscMark.Markdown.Abstractions.Syntax;

namespace EscMark.Markdown.Syntax.Tokenizers;

/// <summary>
/// Strategy interface for tokenizing a single line of a specific language family.
/// </summary>
internal interface ILanguageTokenizer
{
    /// <summary>
    /// Tokenizes <paramref name="line"/> starting from <paramref name="state"/> and returns the spans plus next state.
    /// </summary>
    HighlightedLine TokenizeLine(ReadOnlySpan<char> line, SyntaxLineState state);
}
