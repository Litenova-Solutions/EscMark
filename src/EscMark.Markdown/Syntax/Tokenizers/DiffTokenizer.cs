using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Syntax.Tokenizers;

/// <summary>
/// Tokenizes unified diff patch lines directly into a <see cref="SpanSlabArena"/>.
/// </summary>
internal sealed class DiffTokenizer : ILanguageTokenizer
{
    public HighlightedLine TokenizeLine(ReadOnlyMemory<char> line, SyntaxLineState state, SpanSlabArena arena, int sourceOffsetBase = -1)
    {
        ReadOnlySpan<char> span = line.Span;
        if (span.IsEmpty)
        {
            return new HighlightedLine { Spans = ReadOnlyMemory<StyledSpan>.Empty, NextState = state };
        }

        TextStyle style = span[0] switch
        {
            '+' when !span.StartsWith("+++", StringComparison.Ordinal) => SyntaxPalette.DiffAdd,
            '-' when !span.StartsWith("---", StringComparison.Ordinal) => SyntaxPalette.DiffRemove,
            '@' => SyntaxPalette.DiffHeader,
            '+' or '-' => SyntaxPalette.Keyword,
            _ => SyntaxPalette.Plain,
        };

        SourceRange? range = sourceOffsetBase >= 0 ? new SourceRange(sourceOffsetBase, span.Length) : null;
        return new HighlightedLine
        {
            Spans = arena.Single(new StyledSpan(line, style, null, range)),
            NextState = state,
        };
    }
}
