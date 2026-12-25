using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Syntax.Tokenizers;

/// <summary>
/// Tokenizes Markdown lines when rendered inside a fenced code block directly into a <see cref="SpanSlabArena"/>.
/// </summary>
internal sealed class MarkdownFenceTokenizer : ILanguageTokenizer
{
    public HighlightedLine TokenizeLine(ReadOnlyMemory<char> line, SyntaxLineState state, SpanSlabArena arena, int sourceOffsetBase = -1)
    {
        ReadOnlySpan<char> span = line.Span;
        if (span.IsEmpty)
        {
            return new HighlightedLine { Spans = ReadOnlyMemory<StyledSpan>.Empty, NextState = state };
        }

        ReadOnlySpan<char> trimmed = span.TrimStart();
        TextStyle style = trimmed.StartsWith('#')
            ? SyntaxPalette.DiffHeader
            : (trimmed.StartsWith("```", StringComparison.Ordinal) || trimmed.StartsWith("~~~", StringComparison.Ordinal))
                ? SyntaxPalette.Comment
                : trimmed.StartsWith('>')
                    ? SyntaxPalette.Property
                    : SyntaxPalette.Plain;

        SourceRange? range = sourceOffsetBase >= 0 ? new SourceRange(sourceOffsetBase, span.Length) : null;
        return new HighlightedLine
        {
            Spans = arena.Single(new StyledSpan(line, style, null, range)),
            NextState = state,
        };
    }
}
