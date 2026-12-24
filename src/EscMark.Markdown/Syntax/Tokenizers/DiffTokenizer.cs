using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Abstractions.Syntax;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Syntax.Tokenizers;

/// <summary>
/// Tokenizes unified diff patch lines.
/// </summary>
internal sealed class DiffTokenizer : ILanguageTokenizer
{
    public HighlightedLine TokenizeLine(ReadOnlySpan<char> line, SyntaxLineState state)
    {
        if (line.IsEmpty)
        {
            return new HighlightedLine { Spans = [], NextState = state };
        }

        TextStyle style = line[0] switch
        {
            '+' when !line.StartsWith("+++", StringComparison.Ordinal) => SyntaxPalette.DiffAdd,
            '-' when !line.StartsWith("---", StringComparison.Ordinal) => SyntaxPalette.DiffRemove,
            '@' => SyntaxPalette.DiffHeader,
            '+' or '-' => SyntaxPalette.Keyword,
            _ => SyntaxPalette.Plain,
        };

        return new HighlightedLine
        {
            Spans = [new StyledSpan(line.ToString(), style)],
            NextState = state,
        };
    }
}
