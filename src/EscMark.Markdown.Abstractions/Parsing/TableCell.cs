namespace EscMark.Markdown.Abstractions.Parsing;

/// <summary>
/// A single cell inside a parsed Markdown table row.
/// </summary>
public sealed class TableCell
{
    /// <summary>
    /// Shared empty table cell instance.
    /// </summary>
    public static TableCell Empty { get; } = new()
    {
        Spans = [],
    };

    /// <summary>
    /// Ordered styled spans forming the cell content.
    /// </summary>
    public required IReadOnlyList<StyledSpan> Spans { get; init; }
}
