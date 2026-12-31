using System.Globalization;
using EscMark.Linux.Abstractions;
using EscMark.Linux.Graphics;
using EscMark.Linux.Imaging;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Linux.Dialogs;

/// <summary>
/// Paints the interactive preview Image Viewer modal overlay with zoom/pan controls and clipped texture rendering.
/// </summary>
internal sealed class ImageViewerDialogPainter : IModalPainter
{
    private readonly ModalChromePainter _chrome;
    private readonly ImageTextureCache _textureCache;

    /// <summary>Creates an Image Viewer modal painter.</summary>
    /// <param name="chrome">Shared modal chrome helpers.</param>
    /// <param name="textureCache">Asynchronous decoded image texture cache.</param>
    public ImageViewerDialogPainter(ModalChromePainter chrome, ImageTextureCache textureCache)
    {
        ArgumentNullException.ThrowIfNull(chrome);
        ArgumentNullException.ThrowIfNull(textureCache);
        _chrome = chrome;
        _textureCache = textureCache;
    }

    /// <inheritdoc />
    public bool CanPaint(ActiveOverlay overlay) => overlay is ActiveOverlay.ImageViewer;

    /// <inheritdoc />
    public void Paint(PaintContext ctx, ActiveOverlay overlay)
    {
        if (overlay is not ActiveOverlay.ImageViewer viewer)
        {
            return;
        }

        ImageViewerLayout layout = ctx.Dialogs.ComputeImageViewerLayout(viewer);
        PaintFrameAndHeader(ctx, viewer, layout);
        PaintCanvasImage(ctx, viewer, layout);
        PaintFooter(ctx, viewer, layout);
    }

    private void PaintFrameAndHeader(PaintContext ctx, ActiveOverlay.ImageViewer viewer, ImageViewerLayout layout)
    {
        ctx.Batch.Reset();
        ctx.Batch.AddRect(0, 0, ctx.Layout.ViewportWidthPx, ctx.Layout.ViewportHeightPx, new RgbaColor(0, 0, 0, 175));
        ctx.Style.DrawModalFrame(ctx, layout.BoxRect);

        PaneRect canvas = layout.CanvasRect;
        ctx.Batch.AddRect(canvas, ctx.Palette[ColorSlot.Background].WithAlpha(245));

        PaneRect header = layout.HeaderRect;
        int leftmostBtnX = layout.HasLinkTarget
            ? layout.OpenLinkButton.X
            : layout.ShowNavigationButtons
                ? layout.PreviousButton.X
                : layout.ZoomOutButton.X;
        int leftX = header.X + 16;
        int maxTitleAreaPx = Math.Max(ctx.CellWidthPx * 8, leftmostBtnX - leftX - 16);
        float textY = header.Y + ((header.Height - ctx.CellHeightPx) * 0.5f);

        int zoomPct = Math.Max(1, (int)MathF.Round(layout.EffectiveScale * 100f));
        string zoomLabel = viewer.FitToViewport
            ? $"Fit ({zoomPct.ToString(CultureInfo.InvariantCulture)}%)"
            : $"{zoomPct.ToString(CultureInfo.InvariantCulture)}%";
        string metaText = $"  {viewer.IntrinsicSize.WidthPx}x{viewer.IntrinsicSize.HeightPx}  |  {zoomLabel}";
        int metaWidthPx = metaText.Length * ctx.CellWidthPx;

        int titleMaxPx = Math.Max(ctx.CellWidthPx * 6, maxTitleAreaPx - metaWidthPx);
        ReadOnlySpan<char> title = TextTruncator.TruncateToWidth(viewer.Title, titleMaxPx, ctx.CellWidthPx);
        float afterTitle = ctx.Batch.DrawTextRun(
            title,
            leftX,
            textY,
            new TextStyle(ColorSlot.AccentBlue, Flags: TextStyleFlags.Bold),
            ctx.Palette);

        if (maxTitleAreaPx - (int)(afterTitle - leftX) >= ctx.CellWidthPx * 6)
        {
            ReadOnlySpan<char> meta = TextTruncator.TruncateToWidth(metaText, Math.Max(1, leftmostBtnX - (int)afterTitle - 12), ctx.CellWidthPx);
            ctx.Batch.DrawTextRun(meta, afterTitle, textY, new TextStyle(ColorSlot.ForegroundSecondary), ctx.Palette);
        }

        ImageViewerButton? hovered = ctx.Chrome.Hover.ImageViewerButton;
        bool isActualSize = !viewer.FitToViewport && MathF.Abs(layout.EffectiveScale - 1.0f) < 0.02f;

        if (layout.HasLinkTarget)
        {
            _chrome.DrawButton(ctx, layout.OpenLinkButton, "Open Link", DialogButtonKind.Neutral, isFocused: false, isHovered: hovered == ImageViewerButton.OpenLink);
        }

        if (layout.ShowNavigationButtons)
        {
            _chrome.DrawButton(ctx, layout.PreviousButton, "<", DialogButtonKind.Neutral, isFocused: false, isHovered: hovered == ImageViewerButton.Previous);
            _chrome.DrawButton(ctx, layout.NextButton, ">", DialogButtonKind.Neutral, isFocused: false, isHovered: hovered == ImageViewerButton.Next);
        }

        _chrome.DrawButton(ctx, layout.ZoomOutButton, "-", DialogButtonKind.Neutral, isFocused: false, isHovered: hovered == ImageViewerButton.ZoomOut);
        _chrome.DrawButton(ctx, layout.ZoomInButton, "+", DialogButtonKind.Neutral, isFocused: false, isHovered: hovered == ImageViewerButton.ZoomIn);
        _chrome.DrawButton(ctx, layout.FitButton, "Fit", viewer.FitToViewport ? DialogButtonKind.Primary : DialogButtonKind.Neutral, isFocused: viewer.FitToViewport, isHovered: hovered == ImageViewerButton.Fit);
        _chrome.DrawButton(ctx, layout.ActualSizeButton, "1:1", isActualSize ? DialogButtonKind.Primary : DialogButtonKind.Neutral, isFocused: isActualSize, isHovered: hovered == ImageViewerButton.ActualSize);
        _chrome.DrawButton(ctx, layout.CloseButton, "Close", DialogButtonKind.Neutral, isFocused: false, isHovered: hovered == ImageViewerButton.Close);

        ctx.Batch.AddRect(layout.BoxRect.X + 1, header.Bottom, Math.Max(1, layout.BoxRect.Width - 2), 1, ctx.Palette[ColorSlot.Border]);
        ctx.Flush();
    }

    private void PaintCanvasImage(PaintContext ctx, ActiveOverlay.ImageViewer viewer, ImageViewerLayout layout)
    {
        using (ClipScope.Enter(ctx, layout.CanvasRect))
        {
            RgbaColor bg = ctx.Palette[ColorSlot.Background];
            bool isDarkTheme = ((bg.Red * 299) + (bg.Green * 587) + (bg.Blue * 114)) < 128_000;
            int targetW = Math.Clamp(layout.ImageRect.Width, 1, 2048);
            int targetH = Math.Clamp(layout.ImageRect.Height, 1, 2048);
            ImageTextureLookup lookup = _textureCache.GetOrRequestTexture(ctx.RenderTarget, viewer.LocalPath, targetW, targetH, isDarkTheme);
            if (lookup.Status == ImageTextureStatus.Ready && lookup.Texture != nint.Zero)
            {
                PaneRect imgRect = layout.ImageRect;
                ctx.Batch.Reset();
                ctx.Batch.AddRect(imgRect, ctx.Palette[ColorSlot.Surface].WithAlpha(90));
                ctx.Flush();

                ctx.RenderTarget.DrawImage(lookup.Texture, lookup.Dimensions.WidthPx, lookup.Dimensions.HeightPx, imgRect);

                ctx.Batch.Reset();
                RgbaColor frameBorder = ctx.Palette[ColorSlot.Border].WithAlpha(210);
                ctx.Batch.AddRect(imgRect.X - 1, imgRect.Y - 1, imgRect.Width + 2, 1, frameBorder);
                ctx.Batch.AddRect(imgRect.X - 1, imgRect.Bottom, imgRect.Width + 2, 1, frameBorder);
                ctx.Batch.AddRect(imgRect.X - 1, imgRect.Y, 1, imgRect.Height, frameBorder);
                ctx.Batch.AddRect(imgRect.Right, imgRect.Y, 1, imgRect.Height, frameBorder);
                ctx.Flush();
                return;
            }

            ctx.Batch.Reset();
            string statusText = lookup.Status == ImageTextureStatus.Loading ? "Loading image..." : "Could not load image";
            float statusX = layout.CanvasRect.X + Math.Max(12f, (layout.CanvasRect.Width - (statusText.Length * ctx.CellWidthPx)) * 0.5f);
            float statusY = layout.CanvasRect.Y + ((layout.CanvasRect.Height - ctx.CellHeightPx) * 0.5f);
            ctx.Batch.DrawTextRun(statusText, statusX, statusY, new TextStyle(ColorSlot.ForegroundSecondary), ctx.Palette);
            ctx.Flush();
        }
    }

    private static void PaintFooter(PaintContext ctx, ActiveOverlay.ImageViewer viewer, ImageViewerLayout layout)
    {
        ctx.Batch.Reset();
        PaneRect footer = layout.FooterRect;
        ctx.Batch.AddRect(layout.BoxRect.X + 1, footer.Y, Math.Max(1, layout.BoxRect.Width - 2), 1, ctx.Palette[ColorSlot.Border]);

        int smallCellW = Math.Max(1, ctx.Atlas.Fonts.GutterCellWidthPx);
        float textY = footer.Y + ((footer.Height - ctx.CellHeightPx) * 0.5f);
        int leftX = footer.X + 16;

        string rightText = viewer.ImageCount > 1
            ? $"Image {viewer.ImageIndex + 1} / {viewer.ImageCount}"
            : viewer.AltText;
        int rightReservePx = !string.IsNullOrWhiteSpace(rightText)
            ? Math.Min(footer.Width / 3, (rightText.Length * smallCellW) + 24)
            : 0;

        string hintText = viewer.ImageCount > 1
            ? "Wheel: Zoom   Drag: Pan   Double-click: Fit/1:1   [ / ]: Prev/Next   0: Fit   1: 100%   Esc: Close"
            : "Wheel: Zoom   Drag: Pan   Double-click: Fit/1:1   0: Fit   1: 100%   Esc: Close";
        int hintMaxPx = Math.Max(smallCellW * 12, footer.Width - 32 - rightReservePx);
        ReadOnlySpan<char> hint = TextTruncator.TruncateToWidth(hintText, hintMaxPx, smallCellW);
        ctx.Batch.DrawSmallText(hint, leftX, textY, ctx.Palette[ColorSlot.ForegroundSecondary]);

        if (!string.IsNullOrWhiteSpace(rightText))
        {
            ReadOnlySpan<char> rightSpan = TextTruncator.TruncateToWidth(rightText, Math.Max(smallCellW * 6, rightReservePx - 12), smallCellW);
            float rightX = footer.Right - 16 - (rightSpan.Length * smallCellW);
            ctx.Batch.DrawSmallText(rightSpan, rightX, textY, ctx.Palette[ColorSlot.ForegroundSecondary]);
        }

        ctx.Flush();
    }
}
