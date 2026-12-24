namespace EscMark.Markdown.Abstractions.Parsing;

/// <summary>
/// A single row of cells inside a parsed Markdown table.
/// </summary>
public sealed class TableRow
{
    /// <summary>
    /// Ordered cells in this table row.
    /// </summary>
    public required IReadOnlyList<TableCell> Cells { get; init; }
}
