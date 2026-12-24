using EscMark.Markdown.Abstractions.Parsing;

namespace EscMark.Markdown.Syntax;

/// <summary>
/// Output of highlighting a single line, pairing its styled spans with the resulting lexical state for the next line.
/// </summary>
internal sealed class HighlightedLine
{
    public static HighlightedLine Empty { get; } = new()
    {
        Spans = [],
        NextState = SyntaxLineState.Initial,
    };

    public required IReadOnlyList<StyledSpan> Spans { get; init; }

    public required SyntaxLineState NextState { get; init; }
}
