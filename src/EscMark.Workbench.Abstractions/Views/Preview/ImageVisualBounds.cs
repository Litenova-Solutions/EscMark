using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Abstractions.Views.Preview;

/// <summary>
/// Physical-pixel bounding rectangles and resolved source metadata for a standalone rendered Markdown image.
/// </summary>
public sealed class ImageVisualBounds
{
    /// <summary>Outer framed card rectangle of the image or placeholder.</summary>
    public required PaneRect BoxRect { get; init; }

    /// <summary>Inner image content rectangle inset by the card border.</summary>
    public required PaneRect ImageRect { get; init; }

    /// <summary>Resolved local filesystem path when the image exists locally, or <see langword="null"/> otherwise.</summary>
    public string? ResolvedLocalPath { get; init; }

    /// <summary>Whether the image source targets a remote HTTP or HTTPS URL.</summary>
    public bool IsRemote { get; init; }

    /// <summary>Whether the remote image download is currently in progress.</summary>
    public bool IsRemoteLoading { get; init; }

    /// <summary>Human-readable reason why the image failed to resolve or load, or <see langword="null"/> when healthy.</summary>
    public string? FailureReason { get; init; }

    /// <summary>Whether the image is suppressed for the active light or dark theme.</summary>
    public bool IsHiddenByTheme { get; init; }

    /// <summary>Intrinsic pixel dimensions probed from the local image header, or <see langword="null"/> when unavailable.</summary>
    public ImageDimensions? IntrinsicSize { get; init; }
}
