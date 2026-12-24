namespace EscMark.Markdown.Abstractions.Tables;

/// <summary>
/// Result of running a Markdown pipe-table formatting pass over a sequence of logical lines.
/// </summary>
public sealed class TableFormatResult
{
    /// <summary>
    /// Shared result representing a pass that made no modifications.
    /// </summary>
    public static TableFormatResult Unchanged { get; } = new()
    {
        FormattedLines = [],
        TablesFormatted = 0,
    };

    /// <summary>
    /// Gets whether any table row was modified by the formatting pass.
    /// </summary>
    public bool Changed => TablesFormatted > 0;

    /// <summary>
    /// Resulting logical lines after formatting, or empty when <see cref="Unchanged"/> is returned.
    /// </summary>
    public required IReadOnlyList<string> FormattedLines { get; init; }

    /// <summary>
    /// Number of Markdown pipe tables reformatted during the pass.
    /// </summary>
    public required int TablesFormatted { get; init; }
}
