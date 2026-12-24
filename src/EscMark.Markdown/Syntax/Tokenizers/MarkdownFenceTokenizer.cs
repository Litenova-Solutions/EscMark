using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Abstractions.Syntax;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Syntax.Tokenizers;

/// <summary>
/// Tokenizes Markdown lines when rendered inside a fenced code block.
/// </summary>
internal sealed class MarkdownFenceTokenizer : ILanguageTokenizer
{
    public HighlightedLine TokenizeLine(ReadOnlySpan<char> line, SyntaxLineState state)
    {
        if (line.IsEmpty)
        {
            return new HighlightedLine { Spans = [], NextState = state };
        }

        ReadOnlySpan<char> trimmed = line.TrimStart();
        TextStyle style = trimmed.StartsWith('#')
            ? SyntaxPalette.DiffHeader
            : (trimmed.StartsWith("```", StringComparison.Ordinal) || trimmed.StartsWith("~~~", StringComparison.Ordinal))
                ? SyntaxPalette.Comment
                : trimmed.StartsWith('>')
                    ? SyntaxPalette.Property
                    : SyntaxPalette.Plain;

        return new HighlightedLine
        {
            Spans = [new StyledSpan(line.ToString(), style)],
            NextState = state,
        };
    }
}
