using EscMark.Markdown.Abstractions.Parsing.Extensions;

namespace EscMark.Markdown.Abstractions.Layout.Regions;

/// <summary>
/// Locates an inline image or linked badge span inside a laid-out visual line.
/// </summary>
public sealed class InlineImageRegion
{
    /// <summary>Gets the typed zero-based identifier of this inline image.</summary>
    public required InlineImageId Id { get; init; }

    /// <summary>Gets the zero-based visual line index containing this inline image span.</summary>
    public required int VisualLineIndex { get; init; }

    /// <summary>Gets the zero-based starting character column of the placeholder span.</summary>
    public required int StartColumn { get; init; }

    /// <summary>Gets the width in character columns reserved for the inline image span.</summary>
    public required int ColumnSpan { get; init; }

    /// <summary>Gets the primary image URL or relative file path.</summary>
    public required string Source { get; init; }

    /// <summary>Gets the optional dark-theme image source.</summary>
    public string? DarkSource { get; init; }

    /// <summary>Gets the optional light-theme image source.</summary>
    public string? LightSource { get; init; }

    /// <summary>Gets the alternative text describing the image.</summary>
    public string AltText { get; init; } = string.Empty;

    /// <summary>Gets the optional hyperlink destination wrapping this image.</summary>
    public string? LinkTarget { get; init; }

    /// <summary>Gets the optional explicit display width in logical pixels.</summary>
    public int? PreferredWidthPx { get; init; }

    /// <summary>Gets the optional explicit display height in logical pixels.</summary>
    public int? PreferredHeightPx { get; init; }

    /// <summary>Gets the optional percentage width relative to the containing column.</summary>
    public int? WidthPercent { get; init; }

    /// <summary>Gets the theme visibility constraint for this image.</summary>
    public ImageThemeVisibility ThemeVisibility { get; init; }

    /// <summary>Gets the zero-based UTF-16 character offset in the Markdown source where this image begins.</summary>
    public required int SourceOffset { get; init; }
}
