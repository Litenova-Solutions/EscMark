namespace EscMark.Markdown.Abstractions.Parsing;

/// <summary>
/// A single logical row of styled spans inside a parsed block such as a code fence or highlighted document.
/// </summary>
public readonly struct StyledTextRow
{
    /// <summary>
    /// Shared empty row value.
    /// </summary>
    public static StyledTextRow Empty => default;

    /// <summary>
    /// Ordered styled spans forming the row.
    /// </summary>
    public ReadOnlyMemory<StyledSpan> Spans { get; init; }
}
