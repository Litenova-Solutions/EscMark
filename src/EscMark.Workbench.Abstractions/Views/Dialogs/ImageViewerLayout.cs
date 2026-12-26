using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Abstractions.Views.Dialogs;

/// <summary>
/// Shared physical-pixel geometry for the centered preview Image Viewer modal overlay,
/// including its toolbar buttons, clipped viewport canvas, and transformed image destination rectangle.
/// </summary>
public sealed class ImageViewerLayout
{
    /// <summary>Outer modal bounding rectangle.</summary>
    public required PaneRect BoxRect { get; init; }

    /// <summary>Top header toolbar rectangle containing the title, zoom readout, and controls.</summary>
    public required PaneRect HeaderRect { get; init; }

    /// <summary>Clipped interactive image viewport rectangle where zooming and panning occur.</summary>
    public required PaneRect CanvasRect { get; init; }

    /// <summary>Bottom footer hint strip rectangle.</summary>
    public required PaneRect FooterRect { get; init; }

    /// <summary>Scaled and panned destination rectangle for the image inside <see cref="CanvasRect"/>.</summary>
    public required PaneRect ImageRect { get; init; }

    /// <summary>Effective scale factor applied to intrinsic pixels (1.0 equals 100% actual size).</summary>
    public required float EffectiveScale { get; init; }

    /// <summary>Computed scale factor that fits the image cleanly within <see cref="CanvasRect"/>.</summary>
    public required float FitScale { get; init; }

    /// <summary>Whether the document contains multiple local images so Prev/Next navigation buttons are shown.</summary>
    public required bool ShowNavigationButtons { get; init; }

    /// <summary>Whether the displayed image has a wrapping hyperlink so the Open Link button is shown.</summary>
    public bool HasLinkTarget { get; init; }

    /// <summary>Open-link toolbar button rectangle when <see cref="HasLinkTarget"/> is <see langword="true"/>.</summary>
    public PaneRect OpenLinkButton { get; init; }

    /// <summary>Previous-image toolbar button rectangle.</summary>
    public required PaneRect PreviousButton { get; init; }

    /// <summary>Next-image toolbar button rectangle.</summary>
    public required PaneRect NextButton { get; init; }

    /// <summary>Zoom-out toolbar button rectangle.</summary>
    public required PaneRect ZoomOutButton { get; init; }

    /// <summary>Zoom-in toolbar button rectangle.</summary>
    public required PaneRect ZoomInButton { get; init; }

    /// <summary>Fit-to-viewport toolbar button rectangle.</summary>
    public required PaneRect FitButton { get; init; }

    /// <summary>Actual-size (1:1) toolbar button rectangle.</summary>
    public required PaneRect ActualSizeButton { get; init; }

    /// <summary>Close toolbar button rectangle.</summary>
    public required PaneRect CloseButton { get; init; }

    /// <summary>Returns the toolbar button under (<paramref name="x"/>, <paramref name="y"/>), or <see langword="null"/>.</summary>
    /// <param name="x">Pointer X coordinate in physical pixels.</param>
    /// <param name="y">Pointer Y coordinate in physical pixels.</param>
    public ImageViewerButton? HitTestButton(int x, int y)
    {
        if (CloseButton.Contains(x, y))
        {
            return ImageViewerButton.Close;
        }

        if (ActualSizeButton.Contains(x, y))
        {
            return ImageViewerButton.ActualSize;
        }

        if (FitButton.Contains(x, y))
        {
            return ImageViewerButton.Fit;
        }

        if (ZoomInButton.Contains(x, y))
        {
            return ImageViewerButton.ZoomIn;
        }

        if (ZoomOutButton.Contains(x, y))
        {
            return ImageViewerButton.ZoomOut;
        }

        if (ShowNavigationButtons && NextButton.Contains(x, y))
        {
            return ImageViewerButton.Next;
        }

        if (ShowNavigationButtons && PreviousButton.Contains(x, y))
        {
            return ImageViewerButton.Previous;
        }

        if (HasLinkTarget && OpenLinkButton.Contains(x, y))
        {
            return ImageViewerButton.OpenLink;
        }

        return null;
    }
}
