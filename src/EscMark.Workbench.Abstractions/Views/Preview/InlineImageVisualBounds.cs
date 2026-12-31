using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Abstractions.Views.Preview;

/// <summary>
/// Physical-pixel bounding rectangle and resolved media state for an inline Markdown image span.
/// </summary>
public sealed class InlineImageVisualBounds
{
    /// <summary>Physical-pixel destination rectangle for this inline image.</summary>
    public required PaneRect Rect { get; init; }

    /// <summary>Original image source path or URL.</summary>
    public required string Source { get; init; }

    /// <summary>Alternative text describing the image.</summary>
    public required string AltText { get; init; }

    /// <summary>Optional hyperlink destination activated when this image is clicked.</summary>
    public string? LinkTarget { get; init; }

    /// <summary>Resolved absolute local file path when available, or <see langword="null"/> otherwise.</summary>
    public string? ResolvedLocalPath { get; init; }

    /// <summary>Whether the image source targets a remote HTTP or HTTPS URL.</summary>
    public bool IsRemote { get; init; }

    /// <summary>Whether a remote image download is currently in progress.</summary>
    public bool IsRemoteLoading { get; init; }

    /// <summary>Human-readable reason why the image failed to resolve or load, or <see langword="null"/> when healthy.</summary>
    public string? FailureReason { get; init; }

    /// <summary>Whether the image is suppressed for the active light or dark theme.</summary>
    public bool IsHiddenByTheme { get; init; }

    /// <summary>Intrinsic pixel dimensions of the resolved image when known.</summary>
    public ImageDimensions? IntrinsicSize { get; init; }
}
