using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Abstractions.Views.Preview;

/// <summary>
/// Resolved physical-pixel geometry and media state for a single item inside an <see cref="ImageStripVisualBounds"/>.
/// </summary>
public sealed class ImageStripItemBounds
{
    /// <summary>Physical-pixel destination rectangle for this badge or inline image.</summary>
    public required PaneRect Rect { get; init; }

    /// <summary>Fallback text label displayed inside a pill when offline or while loading.</summary>
    public required string DisplayLabel { get; init; }

    /// <summary>Optional hyperlink destination activated when this item is clicked.</summary>
    public string? LinkTarget { get; init; }

    /// <summary>Original image source path or URL.</summary>
    public required string Source { get; init; }

    /// <summary>Resolved absolute local file path when ready for texture upload, or <see langword="null"/> otherwise.</summary>
    public string? ResolvedLocalPath { get; init; }

    /// <summary>Whether the source is a remote HTTP or HTTPS URL.</summary>
    public bool IsRemote { get; init; }

    /// <summary>Whether an asynchronous remote download is currently in flight.</summary>
    public bool IsRemoteLoading { get; init; }

    /// <summary>Human-readable reason why the image failed to resolve or load, or <see langword="null"/> when healthy.</summary>
    public string? FailureReason { get; init; }

    /// <summary>Whether the image is suppressed for the active light or dark theme.</summary>
    public bool IsHiddenByTheme { get; init; }

    /// <summary>Intrinsic pixel dimensions of the resolved image when known.</summary>
    public ImageDimensions? IntrinsicSize { get; init; }
}
