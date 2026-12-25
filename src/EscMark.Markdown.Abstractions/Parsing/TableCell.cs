namespace EscMark.Markdown.Abstractions.Parsing;

/// <summary>
/// A single cell inside a parsed Markdown table row.
/// </summary>
public readonly struct TableCell
{
    /// <summary>
    /// Shared empty table cell value.
    /// </summary>
    public static TableCell Empty => default;

    /// <summary>
    /// Ordered styled spans forming the cell content.
    /// </summary>
    public ReadOnlyMemory<StyledSpan> Spans { get; init; }
}
