namespace EscMark.Markdown.Abstractions.Parsing;

/// <summary>
/// A single logical row of styled spans inside a parsed block such as a code fence or highlighted document.
/// </summary>
public sealed class StyledTextRow
{
    /// <summary>
    /// Shared empty row instance.
    /// </summary>
    public static StyledTextRow Empty { get; } = new()
    {
        Spans = [],
    };

    /// <summary>
    /// Ordered styled spans forming the row.
    /// </summary>
    public required IReadOnlyList<StyledSpan> Spans { get; init; }
}
