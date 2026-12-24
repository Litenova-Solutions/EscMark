using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Layout;

namespace EscMark.Workbench.Components.Dialogs;

/// <summary>
/// Domain aggregate root managing active modal overlays, help scrolling, dialog geometry calculation, and About summary formatting.
/// </summary>
internal sealed class DialogOverlay : IDialogView
{
    private const int MaxHelpScrollLines = 24;

    private readonly WorkspaceLayout _layout;
    private readonly ImageViewerViewport _imageViewer = new();

    /// <summary>Initializes the dialog overlay aggregate.</summary>
    public DialogOverlay(WorkspaceLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        _layout = layout;
    }

    /// <inheritdoc />
    public ActiveOverlay Overlay { get; private set; } = new ActiveOverlay.None();

    /// <inheritdoc />
    public int HelpScrollLine { get; private set; }

    /// <summary>Whether any modal overlay is currently active.</summary>
    public bool IsOpen => Overlay is not ActiveOverlay.None;

    /// <summary>Opens the specified modal overlay, resetting help scroll when opening Help.</summary>
    public void Open(ActiveOverlay overlay)
    {
        ArgumentNullException.ThrowIfNull(overlay);
        if (overlay is ActiveOverlay.Help)
        {
            HelpScrollLine = 0;
        }

        Overlay = overlay;
    }

    /// <summary>Closes the active modal overlay.</summary>
    public void Close() => Overlay = new ActiveOverlay.None();

    /// <summary>Replaces the active modal overlay state.</summary>
    public void UpdateOverlay(ActiveOverlay next)
    {
        ArgumentNullException.ThrowIfNull(next);
        Overlay = next;
    }

    /// <summary>Scrolls the Help keybindings dialog by <paramref name="deltaLines"/> lines.</summary>
    public void ScrollHelp(int deltaLines)
        => HelpScrollLine = Math.Clamp(HelpScrollLine + deltaLines, 0, MaxHelpScrollLines);

    /// <inheritdoc />
    public UnsavedDialogLayout ComputeUnsavedLayout()
    {
        int cellW = _layout.CellWidthPx;
        int cellH = _layout.CellHeightPx;

        int boxW = Math.Clamp((60 * cellW) + 48, 480, Math.Max(480, _layout.ViewportWidthPx - 64));
        int boxH = Math.Clamp((cellH * 7) + 52, 190, Math.Max(190, _layout.ViewportHeightPx - 48));
        int boxX = (_layout.ViewportWidthPx - boxW) / 2;
        int boxY = (_layout.ViewportHeightPx - boxH) / 2;

        int btnH = Math.Max(30, cellH + 12);
        int btnY = boxY + boxH - btnH - 18;
        const int gap = 10;

        int dontSaveW = Math.Max(110, (10 * cellW) + 28);
        int cancelW = Math.Max(84, (6 * cellW) + 28);
        int saveW = Math.Max(84, (4 * cellW) + 34);

        PaneRect dontSaveRect = new(boxX + 20, btnY, dontSaveW, btnH);
        PaneRect saveRect = new(boxX + boxW - 20 - saveW, btnY, saveW, btnH);
        PaneRect cancelRect = new(saveRect.X - gap - cancelW, btnY, cancelW, btnH);

        return new UnsavedDialogLayout
        {
            BoxRect = new PaneRect(boxX, boxY, boxW, boxH),
            DontSaveButton = dontSaveRect,
            CancelButton = cancelRect,
            SaveButton = saveRect,
        };
    }

    /// <inheritdoc />
    public AboutDialogLayout ComputeAboutLayout()
    {
        int cellW = _layout.CellWidthPx;
        int cellH = _layout.CellHeightPx;

        int boxW = Math.Clamp((52 * cellW) + 48, 440, Math.Max(440, _layout.ViewportWidthPx - 64));
        int boxH = Math.Clamp((cellH * 13) + 74, 310, Math.Max(310, _layout.ViewportHeightPx - 48));
        int boxX = (_layout.ViewportWidthPx - boxW) / 2;
        int boxY = (_layout.ViewportHeightPx - boxH) / 2;

        int btnH = Math.Max(30, cellH + 12);
        int btnY = boxY + boxH - btnH - 18;
        int copyW = Math.Max(110, (9 * cellW) + 28);
        int closeW = Math.Max(84, (5 * cellW) + 32);

        return new AboutDialogLayout
        {
            BoxRect = new PaneRect(boxX, boxY, boxW, boxH),
            CopyInfoButton = new PaneRect(boxX + 20, btnY, copyW, btnH),
            CloseButton = new PaneRect(boxX + boxW - 20 - closeW, btnY, closeW, btnH),
        };
    }

    /// <summary>Formats the clipboard summary displayed when Copy Info is clicked in the About dialog.</summary>
    public string FormatAboutClipboardInfo(string platformBackendName)
        => AppMetadata.Current.FormatClipboardSummary(platformBackendName);

    /// <inheritdoc />
    public ImageViewerLayout ComputeImageViewerLayout(ActiveOverlay.ImageViewer viewer)
        => _imageViewer.ComputeLayout(viewer, _layout);

    /// <summary>Zooms the active Image Viewer overlay around an optional pointer anchor.</summary>
    public bool ZoomImageViewer(float factor, int? anchorX, int? anchorY)
    {
        if (Overlay is not ActiveOverlay.ImageViewer viewer)
        {
            return false;
        }

        Overlay = _imageViewer.ZoomAt(viewer, factor, anchorX, anchorY, _layout);
        return true;
    }

    /// <summary>Resets the active Image Viewer overlay to 100% actual size centered in the canvas.</summary>
    public bool SetImageViewerActualSize()
    {
        if (Overlay is not ActiveOverlay.ImageViewer viewer)
        {
            return false;
        }

        Overlay = _imageViewer.SetActualSize(viewer);
        return true;
    }

    /// <summary>Fits the active Image Viewer overlay cleanly inside the canvas and resets pan.</summary>
    public bool FitImageViewer()
    {
        if (Overlay is not ActiveOverlay.ImageViewer viewer)
        {
            return false;
        }

        Overlay = _imageViewer.ResetFit(viewer);
        return true;
    }

    /// <summary>Pans the active Image Viewer overlay by (<paramref name="deltaX"/>, <paramref name="deltaY"/>) physical pixels.</summary>
    public bool PanImageViewer(float deltaX, float deltaY)
    {
        if (Overlay is not ActiveOverlay.ImageViewer viewer)
        {
            return false;
        }

        Overlay = _imageViewer.PanBy(viewer, deltaX, deltaY, _layout);
        return true;
    }

    /// <summary>Toggles the active Image Viewer overlay between Fit and 100% (or 200%) anchored on (<paramref name="anchorX"/>, <paramref name="anchorY"/>).</summary>
    public bool ToggleImageViewerFitOrActual(int anchorX, int anchorY)
    {
        if (Overlay is not ActiveOverlay.ImageViewer viewer)
        {
            return false;
        }

        Overlay = _imageViewer.ToggleFitOrActual(viewer, anchorX, anchorY, _layout);
        return true;
    }
}
