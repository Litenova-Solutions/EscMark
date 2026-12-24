namespace EscMark.Markdown.Abstractions.Layout;

/// <summary>
/// Visual row and column metrics for a framed code block inside a <see cref="DocumentLayout"/>.
/// </summary>
public sealed class CodeBlockFrameMetrics
{
    /// <summary>
    /// Visual line index of the code block's top frame row.
    /// </summary>
    public required int HeaderLineIndex { get; init; }

    /// <summary>
    /// Visual line index of the code block's bottom frame row.
    /// </summary>
    public required int EndLineIndex { get; init; }

    /// <summary>
    /// Number of blockquote indent columns preceding the code frame's left edge.
    /// </summary>
    public required int BlockquoteColumns { get; init; }

    /// <summary>
    /// Visible inner character columns available for code inside the frame borders.
    /// </summary>
    public required int BoxContentColumns { get; init; }

    /// <summary>
    /// Longest line length in characters across all lines in this code block.
    /// </summary>
    public required int MaxContentColumns { get; init; }

    /// <summary>
    /// Zero-based character column immediately after the right border of the code frame.
    /// </summary>
    public required int BoxEndColumn { get; init; }

    /// <summary>
    /// Gets whether any line in the code block exceeds the visible inner frame width.
    /// </summary>
    public bool NeedsHorizontalScroll => MaxContentColumns > BoxContentColumns;
}
