using EscMark.Markdown.Abstractions.Parsing.Extensions;

namespace EscMark.Markdown.Abstractions.Parsing;

/// <summary>
/// A single inline image or linked badge inside a <see cref="MarkdownBlock.ImageStrip"/>.
/// </summary>
public sealed class ImageStripItem
{
    /// <summary>Raw image URL or relative file path.</summary>
    public required string Source { get; init; }

    /// <summary>Alternative text or badge label displayed when offline or while loading.</summary>
    public required string AltText { get; init; }

    /// <summary>Optional hyperlink target wrapping this image, or <see langword="null"/> when unlinked.</summary>
    public string? LinkTarget { get; init; }

    /// <summary>Optional explicit display width hint in logical pixels.</summary>
    public int? PreferredWidthPx { get; init; }

    /// <summary>Optional explicit display height hint in logical pixels.</summary>
    public int? PreferredHeightPx { get; init; }

    /// <summary>Optional percentage width hint relative to the containing row (for example 50 for two-column grids).</summary>
    public int? WidthPercent { get; init; }

    /// <summary>Optional dark-theme image source extracted from a <c>&lt;picture&gt;</c> element.</summary>
    public string? DarkSource { get; init; }

    /// <summary>Optional light-theme image source extracted from a <c>&lt;picture&gt;</c> element.</summary>
    public string? LightSource { get; init; }

    /// <summary>Theme visibility constraint derived from URL fragment suffixes such as <c>#gh-dark-mode-only</c>.</summary>
    public ImageThemeVisibility ThemeVisibility { get; init; }

    /// <summary>Zero-based UTF-16 character offset in the Markdown source where this item begins.</summary>
    public required int SourceOffset { get; init; }
}
