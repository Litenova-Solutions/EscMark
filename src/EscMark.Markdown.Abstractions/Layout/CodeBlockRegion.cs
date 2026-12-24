namespace EscMark.Markdown.Abstractions.Layout;

/// <summary>
/// Locates a framed code block inside a <see cref="DocumentLayout"/>.
/// </summary>
public sealed class CodeBlockRegion
{
    /// <summary>
    /// Typed zero-based identifier of this code block within its document.
    /// </summary>
    public required CodeBlockId Id { get; init; }

    /// <summary>
    /// Visual row and column metrics of the code block frame.
    /// </summary>
    public required CodeBlockFrameMetrics Frame { get; init; }

    /// <summary>
    /// Optional language label extracted from the fence info string.
    /// </summary>
    public required string LanguageLabel { get; init; }

    /// <summary>
    /// Original unformatted source text of the code block.
    /// </summary>
    public required string RawCode { get; init; }

    /// <summary>
    /// Gets whether any line in this code block exceeds the visible inner frame width.
    /// </summary>
    public bool NeedsHorizontalScroll => Frame.NeedsHorizontalScroll;

    /// <summary>
    /// Returns whether <paramref name="visualLine"/> falls within this code block's inclusive frame bounds.
    /// </summary>
    /// <param name="visualLine">Zero-based visual line index to check.</param>
    /// <returns><see langword="true"/> when the line lies between the header and end frame lines inclusive.</returns>
    public bool ContainsVisualLine(int visualLine)
        => visualLine >= Frame.HeaderLineIndex && visualLine <= Frame.EndLineIndex;
}
