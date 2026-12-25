namespace EscMark.Markdown.Abstractions.Tables;

/// <summary>
/// Locates a Markdown pipe table block within a sequence of logical source lines.
/// </summary>
public sealed class EditorTableRegion
{
    /// <summary>
    /// Typed zero-based identifier of this table within the document.
    /// </summary>
    public required EditorTableId Id { get; init; }

    /// <summary>
    /// Half-open logical line range spanned by the table block.
    /// </summary>
    public required LineRange Lines { get; init; }

    /// <summary>
    /// Zero-based logical line index of the table header row.
    /// </summary>
    public required int HeaderLine { get; init; }

    /// <summary>
    /// Zero-based logical line index of the table delimiter row.
    /// </summary>
    public required int DelimiterLine { get; init; }

    /// <summary>
    /// Whether formatting this table would change at least one source line.
    /// </summary>
    public bool NeedsFormatting { get; init; }

    /// <summary>
    /// Whether this scrollable editor block represents a fenced code block rather than a pipe table.
    /// </summary>
    public bool IsCodeFence { get; init; }
}
