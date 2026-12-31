using EscMark.Markdown.Abstractions.Parsing.Extensions;

namespace EscMark.Markdown.Abstractions.Layout;

/// <summary>
/// Locates a standalone Markdown image region inside a <see cref="DocumentLayout"/>.
/// </summary>
public sealed class ImageRegion
{
    /// <summary>
    /// Typed zero-based identifier of this image region within its document.
    /// </summary>
    public required ImageId Id { get; init; }

    /// <summary>
    /// Raw image URL or relative file path from the Markdown source.
    /// </summary>
    public required string Source { get; init; }

    /// <summary>
    /// Alternative text describing the image, or empty when omitted.
    /// </summary>
    public required string AltText { get; init; }

    /// <summary>
    /// Hyperlink destination when the image is wrapped in a link, or <see langword="null"/> otherwise.
    /// </summary>
    public string? LinkTarget { get; init; }

    /// <summary>
    /// Zero-based visual line index of the anchor line emitted for this image.
    /// </summary>
    public required int VisualLineIndex { get; init; }

    /// <summary>
    /// One-based Markdown source line number where this image begins, or <see langword="null"/> for synthetic blocks.
    /// </summary>
    public int? SourceLineNumber { get; init; }

    /// <summary>
    /// Leading blockquote indentation width in character columns.
    /// </summary>
    public required int BlockquoteColumns { get; init; }

    /// <summary>
    /// Zero-based UTF-16 character offset in the Markdown source where this image begins.
    /// </summary>
    public required int SourceOffset { get; init; }

    /// <summary>
    /// Optional dark-theme image source from an HTML <c>&lt;picture&gt;</c> element.
    /// </summary>
    public string? DarkSource { get; init; }

    /// <summary>
    /// Optional light-theme image source from an HTML <c>&lt;picture&gt;</c> element.
    /// </summary>
    public string? LightSource { get; init; }

    /// <summary>
    /// Optional explicit display width hint in logical pixels.
    /// </summary>
    public int? PreferredWidthPx { get; init; }

    /// <summary>
    /// Optional explicit display height hint in logical pixels.
    /// </summary>
    public int? PreferredHeightPx { get; init; }

    /// <summary>
    /// Optional percentage width relative to the containing content width.
    /// </summary>
    public int? WidthPercent { get; init; }

    /// <summary>
    /// Theme visibility constraint derived from URL fragment suffixes such as <c>#gh-dark-mode-only</c>.
    /// </summary>
    public ImageThemeVisibility ThemeVisibility { get; init; }

    /// <summary>
    /// Whether the image should be horizontally centered within the preview content width.
    /// </summary>
    public bool Centered { get; init; }

    /// <summary>
    /// Horizontal alignment hint for this image region.
    /// </summary>
    public TextAlignment Alignment { get; init; }
}
