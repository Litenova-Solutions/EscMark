using EscMark.Markdown.Abstractions.Parsing;

namespace EscMark.Markdown.Abstractions.Layout;

/// <summary>
/// Locates a horizontal flowing row of inline images or linked badges inside a <see cref="DocumentLayout"/>.
/// </summary>
public sealed class ImageStripRegion
{
    /// <summary>Typed zero-based identifier of this image strip within its document.</summary>
    public required ImageStripId Id { get; init; }

    /// <summary>Ordered inline image or badge items arranged horizontally.</summary>
    public required IReadOnlyList<ImageStripItem> Items { get; init; }

    /// <summary>Zero-based visual line index of the anchor line emitted for this strip.</summary>
    public required int VisualLineIndex { get; init; }

    /// <summary>One-based Markdown source line number where this strip begins, or <see langword="null"/> for synthetic blocks.</summary>
    public int? SourceLineNumber { get; init; }

    /// <summary>Leading blockquote indentation width in character columns.</summary>
    public required int BlockquoteColumns { get; init; }

    /// <summary>Zero-based UTF-16 character offset in the Markdown source where this strip begins.</summary>
    public required int SourceOffset { get; init; }

    /// <summary>Whether wrapped rows of this strip should be horizontally centered within the preview content width.</summary>
    public bool Centered { get; init; }
}
