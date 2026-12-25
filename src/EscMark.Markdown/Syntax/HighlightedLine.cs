using EscMark.Markdown.Abstractions.Parsing;

namespace EscMark.Markdown.Syntax;

/// <summary>
/// Output of highlighting a single line, pairing its styled spans with the resulting lexical state for the next line.
/// </summary>
internal readonly struct HighlightedLine
{
    public static HighlightedLine Empty => new()
    {
        Spans = ReadOnlyMemory<StyledSpan>.Empty,
        NextState = SyntaxLineState.Initial,
    };

    public required ReadOnlyMemory<StyledSpan> Spans { get; init; }

    public required SyntaxLineState NextState { get; init; }
}
