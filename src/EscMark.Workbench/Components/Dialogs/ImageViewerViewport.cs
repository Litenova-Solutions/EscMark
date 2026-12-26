using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Layout;

namespace EscMark.Workbench.Components.Dialogs;

/// <summary>
/// Computes centered modal layout, cursor-anchored zoom, and softly clamped pan transforms for <see cref="ActiveOverlay.ImageViewer"/>.
/// </summary>
internal sealed class ImageViewerViewport
{
    public const float MinZoom = 0.10f;
    public const float MaxZoom = 16.0f;

    private const int OuterMarginX = 36;
    private const int OuterMarginY = 28;
    private const int CanvasPaddingPx = 14;
    private const float PanOverflowMarginPx = 24f;

    /// <summary>Computes physical-pixel geometry for the Image Viewer modal and its transformed image rectangle.</summary>
    public ImageViewerLayout ComputeLayout(ActiveOverlay.ImageViewer viewer, WorkspaceLayout layout)
    {
        ArgumentNullException.ThrowIfNull(viewer);
        ArgumentNullException.ThrowIfNull(layout);

        int vpW = Math.Max(320, layout.ViewportWidthPx);
        int vpH = Math.Max(240, layout.ViewportHeightPx);
        int cellW = Math.Max(1, layout.CellWidthPx);
        int cellH = Math.Max(10, layout.CellHeightPx);

        int boxW = Math.Clamp((int)(vpW * 0.90f), Math.Min(560, vpW - 24), Math.Max(300, vpW - (OuterMarginX * 2)));
        int boxH = Math.Clamp((int)(vpH * 0.88f), Math.Min(360, vpH - 24), Math.Max(220, vpH - (OuterMarginY * 2)));
        int boxX = (vpW - boxW) / 2;
        int boxY = (vpH - boxH) / 2;
        var boxRect = new PaneRect(boxX, boxY, boxW, boxH);

        int headerH = Math.Max(42, cellH + 22);
        int footerH = Math.Max(28, cellH + 12);
        var headerRect = new PaneRect(boxX, boxY, boxW, headerH);
        var footerRect = new PaneRect(boxX, boxRect.Bottom - footerH, boxW, footerH);
        var canvasRect = new PaneRect(
            boxX + 1,
            headerRect.Bottom + 1,
            Math.Max(1, boxW - 2),
            Math.Max(1, footerRect.Y - headerRect.Bottom - 2));

        int btnH = Math.Max(24, headerH - 14);
        int btnY = headerRect.Y + ((headerH - btnH) / 2);
        const int gap = 6;
        int rightX = headerRect.Right - 14;

        int closeW = Math.Max(62, (5 * cellW) + 22);
        var closeBtn = new PaneRect(rightX - closeW, btnY, closeW, btnH);
        rightX = closeBtn.X - gap;

        int actualW = Math.Max(46, (3 * cellW) + 20);
        var actualBtn = new PaneRect(rightX - actualW, btnY, actualW, btnH);
        rightX = actualBtn.X - gap;

        int fitW = Math.Max(46, (3 * cellW) + 20);
        var fitBtn = new PaneRect(rightX - fitW, btnY, fitW, btnH);
        rightX = fitBtn.X - gap;

        int stepBtnW = Math.Max(btnH, cellW + 24);
        var zoomInBtn = new PaneRect(rightX - stepBtnW, btnY, stepBtnW, btnH);
        rightX = zoomInBtn.X - gap;

        var zoomOutBtn = new PaneRect(rightX - stepBtnW, btnY, stepBtnW, btnH);
        rightX = zoomOutBtn.X - (gap * 2);

        bool showNav = viewer.ImageCount > 1;
        PaneRect nextBtn = default;
        PaneRect prevBtn = default;
        if (showNav)
        {
            nextBtn = new PaneRect(rightX - stepBtnW, btnY, stepBtnW, btnH);
            prevBtn = new PaneRect(nextBtn.X - gap - stepBtnW, btnY, stepBtnW, btnH);
            rightX = prevBtn.X - (gap * 2);
        }

        bool hasLink = !string.IsNullOrWhiteSpace(viewer.LinkTarget);
        PaneRect openLinkBtn = default;
        if (hasLink)
        {
            int linkBtnW = Math.Max(84, (9 * cellW) + 22);
            openLinkBtn = new PaneRect(rightX - linkBtnW, btnY, linkBtnW, btnH);
        }

        int imgW = Math.Max(1, viewer.IntrinsicSize.WidthPx);
        int imgH = Math.Max(1, viewer.IntrinsicSize.HeightPx);
        int availW = Math.Max(32, canvasRect.Width - (CanvasPaddingPx * 2));
        int availH = Math.Max(32, canvasRect.Height - (CanvasPaddingPx * 2));
        float fitScale = Math.Clamp(Math.Min((float)availW / imgW, (float)availH / imgH), 0.05f, 3.0f);
        float effectiveScale = viewer.FitToViewport ? fitScale : Math.Clamp(viewer.Zoom, MinZoom, MaxZoom);

        int drawW = Math.Max(1, (int)MathF.Round(imgW * effectiveScale));
        int drawH = Math.Max(1, (int)MathF.Round(imgH * effectiveScale));
        (float panX, float panY) = ClampPan(viewer.FitToViewport ? 0f : viewer.PanX, viewer.FitToViewport ? 0f : viewer.PanY, drawW, drawH, canvasRect);

        float centerX = canvasRect.X + (canvasRect.Width * 0.5f) + panX;
        float centerY = canvasRect.Y + (canvasRect.Height * 0.5f) + panY;
        var imageRect = new PaneRect(
            (int)MathF.Round(centerX - (drawW * 0.5f)),
            (int)MathF.Round(centerY - (drawH * 0.5f)),
            drawW,
            drawH);

        return new ImageViewerLayout
        {
            BoxRect = boxRect,
            HeaderRect = headerRect,
            CanvasRect = canvasRect,
            FooterRect = footerRect,
            ImageRect = imageRect,
            EffectiveScale = effectiveScale,
            FitScale = fitScale,
            ShowNavigationButtons = showNav,
            HasLinkTarget = hasLink,
            OpenLinkButton = openLinkBtn,
            PreviousButton = prevBtn,
            NextButton = nextBtn,
            ZoomOutButton = zoomOutBtn,
            ZoomInButton = zoomInBtn,
            FitButton = fitBtn,
            ActualSizeButton = actualBtn,
            CloseButton = closeBtn,
        };
    }

    /// <summary>Returns a new overlay zoomed by <paramref name="factor"/> anchored on (<paramref name="anchorX"/>, <paramref name="anchorY"/>).</summary>
    public ActiveOverlay.ImageViewer ZoomAt(
        ActiveOverlay.ImageViewer viewer,
        float factor,
        int? anchorX,
        int? anchorY,
        WorkspaceLayout layout)
    {
        ImageViewerLayout current = ComputeLayout(viewer, layout);
        float oldScale = Math.Max(0.01f, current.EffectiveScale);
        float newScale = Math.Clamp(oldScale * factor, MinZoom, MaxZoom);

        float cx = current.CanvasRect.X + (current.CanvasRect.Width * 0.5f);
        float cy = current.CanvasRect.Y + (current.CanvasRect.Height * 0.5f);
        float oldPanX = viewer.FitToViewport ? 0f : viewer.PanX;
        float oldPanY = viewer.FitToViewport ? 0f : viewer.PanY;

        float ax = anchorX ?? cx;
        float ay = anchorY ?? cy;
        float ratio = newScale / oldScale;
        float dx = ax - (cx + oldPanX);
        float dy = ay - (cy + oldPanY);
        float nextPanX = oldPanX + (dx * (1.0f - ratio));
        float nextPanY = oldPanY + (dy * (1.0f - ratio));

        int drawW = Math.Max(1, (int)MathF.Round(Math.Max(1, viewer.IntrinsicSize.WidthPx) * newScale));
        int drawH = Math.Max(1, (int)MathF.Round(Math.Max(1, viewer.IntrinsicSize.HeightPx) * newScale));
        (nextPanX, nextPanY) = ClampPan(nextPanX, nextPanY, drawW, drawH, current.CanvasRect);

        return WithTransform(viewer, fitToViewport: false, zoom: newScale, panX: nextPanX, panY: nextPanY);
    }

    /// <summary>Returns a new overlay displaying the image at 100% actual size centered in the canvas.</summary>
    public ActiveOverlay.ImageViewer SetActualSize(ActiveOverlay.ImageViewer viewer)
        => WithTransform(viewer, fitToViewport: false, zoom: 1.0f, panX: 0f, panY: 0f);

    /// <summary>Returns a new overlay fitted cleanly to the canvas with pan reset to center.</summary>
    public ActiveOverlay.ImageViewer ResetFit(ActiveOverlay.ImageViewer viewer)
        => WithTransform(viewer, fitToViewport: true, zoom: 1.0f, panX: 0f, panY: 0f);

    /// <summary>Returns a new overlay panned by (<paramref name="deltaX"/>, <paramref name="deltaY"/>) physical pixels.</summary>
    public ActiveOverlay.ImageViewer PanBy(ActiveOverlay.ImageViewer viewer, float deltaX, float deltaY, WorkspaceLayout layout)
    {
        ImageViewerLayout current = ComputeLayout(viewer, layout);
        float basePanX = viewer.FitToViewport ? 0f : viewer.PanX;
        float basePanY = viewer.FitToViewport ? 0f : viewer.PanY;
        (float nextPanX, float nextPanY) = ClampPan(
            basePanX + deltaX,
            basePanY + deltaY,
            current.ImageRect.Width,
            current.ImageRect.Height,
            current.CanvasRect);

        return WithTransform(viewer, fitToViewport: viewer.FitToViewport, zoom: current.EffectiveScale, panX: nextPanX, panY: nextPanY);
    }

    /// <summary>Toggles between Fit and 100% actual size (or 200% when Fit is already at 100%) anchored on the clicked point.</summary>
    public ActiveOverlay.ImageViewer ToggleFitOrActual(ActiveOverlay.ImageViewer viewer, int anchorX, int anchorY, WorkspaceLayout layout)
    {
        ImageViewerLayout current = ComputeLayout(viewer, layout);
        if (!viewer.FitToViewport)
        {
            return ResetFit(viewer);
        }

        float targetScale = current.FitScale < 0.95f ? 1.0f : Math.Min(MaxZoom, current.FitScale * 2.0f);
        float factor = targetScale / Math.Max(0.01f, current.EffectiveScale);
        return ZoomAt(viewer, factor, anchorX, anchorY, layout);
    }

    private static (float PanX, float PanY) ClampPan(float panX, float panY, int drawW, int drawH, PaneRect canvas)
    {
        float maxPanX = drawW <= canvas.Width
            ? 0f
            : ((drawW - canvas.Width) * 0.5f) + PanOverflowMarginPx;
        float maxPanY = drawH <= canvas.Height
            ? 0f
            : ((drawH - canvas.Height) * 0.5f) + PanOverflowMarginPx;

        return (Math.Clamp(panX, -maxPanX, maxPanX), Math.Clamp(panY, -maxPanY, maxPanY));
    }

    private static ActiveOverlay.ImageViewer WithTransform(
        ActiveOverlay.ImageViewer source,
        bool fitToViewport,
        float zoom,
        float panX,
        float panY) => new()
        {
            LocalPath = source.LocalPath,
            Title = source.Title,
            AltText = source.AltText,
            LinkTarget = source.LinkTarget,
            IntrinsicSize = source.IntrinsicSize,
            ImageIndex = source.ImageIndex,
            ImageCount = source.ImageCount,
            FitToViewport = fitToViewport,
            Zoom = zoom,
            PanX = panX,
            PanY = panY,
        };
}
