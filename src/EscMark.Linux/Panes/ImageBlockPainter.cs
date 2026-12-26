using EscMark.Linux.Graphics;
using EscMark.Linux.Imaging;
using EscMark.Linux.Typography;
using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;

namespace EscMark.Linux.Panes;

/// <summary>
/// Paints standalone Markdown images and remote or missing-file placeholder cards inside the preview pane.
/// </summary>
internal sealed class ImageBlockPainter
{
    private readonly ImageTextureCache _textureCache;

    /// <summary>Creates an image block painter backed by <paramref name="textureCache"/>.</summary>
    /// <param name="textureCache">LRU cache of decoded SDL image textures.</param>
    public ImageBlockPainter(ImageTextureCache textureCache)
    {
        ArgumentNullException.ThrowIfNull(textureCache);
        _textureCache = textureCache;
    }

    /// <summary>Paints all visible standalone images and horizontal badge strips within <paramref name="bodyRect"/>.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="bodyRect">Scrollable preview body rectangle.</param>
    public void Paint(PaintContext ctx, PaneRect bodyRect)
    {
        IReadOnlyList<ImageRegion> images = ctx.Document.Layout.Images;
        IReadOnlyList<ImageStripRegion> strips = ctx.Document.Layout.ImageStrips;
        if (images.Count == 0 && strips.Count == 0)
        {
            return;
        }

        IPreviewPaneView preview = ctx.Preview;
        int cellW = ctx.CellWidthPx;
        int cellH = ctx.CellHeightPx;
        int clipInset = Math.Max(1, ctx.Style.GetInnerClipInsetPx(cellW));
        var bodyClip = new PaneRect(bodyRect.X + clipInset, bodyRect.Y, Math.Max(1, bodyRect.Width - (clipInset * 2)), Math.Max(1, bodyRect.Height));
        int stroke = ctx.Style.GetBorderThicknessPx(cellW);
        RgbaColor borderColor = ctx.Style.GetFrameBorderColor(ctx.Palette);

        int padY = ctx.Layout.PanePaddingY;
        int firstVisibleLine = Math.Max(0, preview.LineMetrics.FindLineAtY(preview.ScrollOffsetPx - padY - cellH) - 1);
        int lastVisibleLine = preview.LineMetrics.FindLineAtY(preview.ScrollOffsetPx - padY + bodyRect.Height + cellH) + 1;

        if (strips.Count > 0)
        {
            PaintImageStrips(ctx, preview, strips, bodyRect, bodyClip, firstVisibleLine, lastVisibleLine, cellH);
        }

        if (images.Count == 0)
        {
            return;
        }

        int lo = 0;
        int hi = images.Count;
        while (lo < hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            if (images[mid].VisualLineIndex < firstVisibleLine)
            {
                lo = mid + 1;
            }
            else
            {
                hi = mid;
            }
        }

        for (int i = lo; i < images.Count; i++)
        {
            ImageRegion image = images[i];
            if (image.VisualLineIndex > lastVisibleLine)
            {
                break;
            }

            if (preview.ComputeImageBounds(image) is not { } bounds)
            {
                continue;
            }

            PaneRect boxRect = bounds.BoxRect;
            if (boxRect.Bottom < bodyRect.Y - cellH)
            {
                continue;
            }

            if (boxRect.Y > bodyRect.Bottom + cellH)
            {
                break;
            }

            using (ClipScope.Enter(ctx, bodyClip))
            {
                if (bounds.ResolvedLocalPath is { } localPath)
                {
                    ImageTextureLookup lookup = _textureCache.GetOrRequestTexture(ctx.RenderTarget, localPath);
                    switch (lookup.Status)
                    {
                        case ImageTextureStatus.Ready when lookup.Texture != nint.Zero:
                            bool isFramelessLogo = image.PreferredHeightPx.HasValue || image.PreferredWidthPx.HasValue;
                            PaintLocalImage(ctx, image, bounds, lookup.Texture, lookup.Dimensions.WidthPx, lookup.Dimensions.HeightPx, borderColor, stroke, isFramelessLogo);
                            break;

                        case ImageTextureStatus.Loading:
                            PaintStatusCard(ctx, image, bounds, borderColor, stroke, "Loading image...", isInteractive: false);
                            break;

                        default:
                            PaintPlaceholderCard(ctx, image, bounds, borderColor, stroke);
                            break;
                    }
                }
                else if (bounds.IsRemoteLoading)
                {
                    PaintStatusCard(ctx, image, bounds, borderColor, stroke, "Loading remote image...", isInteractive: false);
                }
                else
                {
                    PaintPlaceholderCard(ctx, image, bounds, borderColor, stroke);
                }
            }
        }
    }

    private void PaintImageStrips(
        PaintContext ctx,
        IPreviewPaneView preview,
        IReadOnlyList<ImageStripRegion> strips,
        PaneRect bodyRect,
        PaneRect bodyClip,
        int firstVisibleLine,
        int lastVisibleLine,
        int cellH)
    {
        int lo = 0;
        int hi = strips.Count;
        while (lo < hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            if (strips[mid].VisualLineIndex < firstVisibleLine)
            {
                lo = mid + 1;
            }
            else
            {
                hi = mid;
            }
        }

        TextStyle fallbackPillStyle = new(ColorSlot.AccentCyan, ColorSlot.Surface, TextStyleFlags.Bold);
        for (int i = lo; i < strips.Count; i++)
        {
            ImageStripRegion strip = strips[i];
            if (strip.VisualLineIndex > lastVisibleLine)
            {
                break;
            }

            if (preview.ComputeImageStripBounds(strip) is not { } bounds)
            {
                continue;
            }

            if (bounds.StripRect.Bottom < bodyRect.Y - cellH)
            {
                continue;
            }

            if (bounds.StripRect.Y > bodyRect.Bottom + cellH)
            {
                break;
            }

            using (ClipScope.Enter(ctx, bodyClip))
            {
                IReadOnlyList<ImageStripItemBounds> items = bounds.Items;
                for (int j = 0; j < items.Count; j++)
                {
                    ImageStripItemBounds item = items[j];
                    if (item.ResolvedLocalPath is { } localPath)
                    {
                        ImageTextureLookup lookup = _textureCache.GetOrRequestTexture(ctx.RenderTarget, localPath);
                        if (lookup.Status == ImageTextureStatus.Ready && lookup.Texture != nint.Zero)
                        {
                            ctx.RenderTarget.DrawImage(lookup.Texture, lookup.Dimensions.WidthPx, lookup.Dimensions.HeightPx, item.Rect);
                            continue;
                        }
                    }

                    ctx.Batch.Reset();
                    ctx.Batch.DrawTextRun($" {item.DisplayLabel} ", item.Rect.X, item.Rect.Y, fallbackPillStyle, ctx.Palette);
                    ctx.Flush();
                }
            }
        }
    }

    private static void PaintLocalImage(
        PaintContext ctx,
        ImageRegion image,
        ImageVisualBounds bounds,
        nint texture,
        int srcWidth,
        int srcHeight,
        RgbaColor borderColor,
        int stroke,
        bool isFramelessLogo)
    {
        if (!isFramelessLogo)
        {
            ctx.Batch.Reset();
            ctx.Batch.AddRect(bounds.ImageRect, ctx.Palette[ColorSlot.Surface].WithAlpha(60));
            ctx.Flush();
        }

        ctx.RenderTarget.DrawImage(texture, srcWidth, srcHeight, bounds.ImageRect);

        PaneRect? linkBtn = ctx.Preview.ComputeImageLinkButtonRect(image);
        if (!isFramelessLogo || linkBtn is { IsVisible: true })
        {
            ctx.Batch.Reset();
            if (!isFramelessLogo)
            {
                DrawBorderFrame(ctx, bounds.BoxRect, borderColor, stroke);
            }

            if (linkBtn is { IsVisible: true } pillRect)
            {
                PaintLinkPill(ctx, pillRect, ctx.Chrome.Hover.ImageLinkButtonId == image.Id);
            }

            ctx.Flush();
        }
    }

    private static void PaintLinkPill(PaintContext ctx, PaneRect rect, bool isHovered)
    {
        RgbaColor backdrop = ctx.Palette[ColorSlot.Background].WithAlpha(220);
        if (ctx.Style.HasRoundedButtons)
        {
            ctx.Batch.AddRoundedRect(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Pill, backdrop);
        }
        else
        {
            ctx.Batch.AddRect(rect, backdrop);
        }

        ctx.Style.DrawButtonChrome(ctx, rect, isHovered, isActive: false, isPrimary: false);

        RgbaColor fg = isHovered
            ? ctx.Palette[ColorSlot.ForegroundBright]
            : ctx.Palette[ColorSlot.AccentBlue];
        GlyphEntry icon = ctx.Atlas.GetIcon(ChromeIcon.Links);
        int iconX = rect.X + 7;
        float iconY = MathF.Round(rect.Y + ((rect.Height - icon.Height) * 0.5f));
        ctx.Batch.AddGlyph(iconX, iconY, icon, fg);

        int smallCellW = Math.Max(1, ctx.Atlas.Fonts.GutterCellWidthPx);
        int textX = iconX + icon.Width + 5;
        int maxTextPx = Math.Max(smallCellW * 2, rect.Right - textX - 6);
        ReadOnlySpan<char> label = TextTruncator.TruncateToWidth("Open Link", maxTextPx, smallCellW);
        float textY = rect.Y + ((rect.Height - ctx.CellHeightPx) * 0.5f);
        ctx.Batch.DrawSmallText(label, textX, textY, fg);
    }

    private static void PaintPlaceholderCard(
        PaintContext ctx,
        ImageRegion image,
        ImageVisualBounds bounds,
        RgbaColor borderColor,
        int stroke)
    {
        string titleText = bounds.IsRemote ? "Remote image (click to open in browser)" : "Image not found";
        bool isInteractive = bounds.IsRemote || image.LinkTarget is not null;
        PaintStatusCard(ctx, image, bounds, borderColor, stroke, titleText, isInteractive);
    }

    private static void PaintStatusCard(
        PaintContext ctx,
        ImageRegion image,
        ImageVisualBounds bounds,
        RgbaColor borderColor,
        int stroke,
        string titleText,
        bool isInteractive)
    {
        PaneRect boxRect = bounds.BoxRect;
        ctx.Batch.Reset();

        RgbaColor surfaceFill = ctx.Palette[ColorSlot.Surface].WithAlpha(110);
        if (ctx.Style.HasCardFrames)
        {
            ctx.Batch.AddRoundedRect(boxRect.X, boxRect.Y, boxRect.Width, boxRect.Height, CornerRadiusKind.Island, surfaceFill);
        }
        else
        {
            ctx.Batch.AddRect(boxRect, surfaceFill);
        }

        DrawBorderFrame(ctx, boxRect, borderColor, stroke);

        int padX = Math.Max(8, ctx.CellWidthPx);
        int textX = boxRect.X + padX;
        int maxTextWidth = Math.Max(ctx.CellWidthPx * 4, boxRect.Width - (padX * 2));
        int smallCellW = Math.Max(1, ctx.Atlas.Fonts.GutterCellWidthPx);
        int lineH = ctx.CellHeightPx + 2;
        float topY = boxRect.Y + Math.Max(4f, (boxRect.Height - (lineH * 2)) * 0.5f);

        ReadOnlySpan<char> title = TextTruncator.TruncateToWidth(titleText, maxTextWidth, smallCellW);
        ctx.Batch.DrawSmallText(title, textX, topY, ctx.Palette[ColorSlot.ForegroundSecondary]);

        string detailText = !string.IsNullOrWhiteSpace(image.AltText) ? image.AltText : image.Source;
        ReadOnlySpan<char> detail = TextTruncator.TruncateToWidth(detailText, maxTextWidth, smallCellW);
        RgbaColor detailColor = isInteractive
            ? ctx.Palette[ColorSlot.AccentBlue]
            : ctx.Palette[ColorSlot.ForegroundMuted];
        ctx.Batch.DrawSmallText(detail, textX, topY + lineH, detailColor);

        ctx.Flush();
    }

    private static void DrawBorderFrame(PaintContext ctx, PaneRect boxRect, RgbaColor borderColor, int stroke)
    {
        if (ctx.Style.HasCardFrames)
        {
            ctx.Batch.AddRoundedBorder(boxRect.X, boxRect.Y, boxRect.Width, boxRect.Height, CornerRadiusKind.Island, borderColor);
        }
        else
        {
            ctx.Batch.AddRect(boxRect.X, boxRect.Y, boxRect.Width, stroke, borderColor);
            ctx.Batch.AddRect(boxRect.X, boxRect.Bottom - stroke, boxRect.Width, stroke, borderColor);
            ctx.Batch.AddRect(boxRect.X, boxRect.Y, stroke, boxRect.Height, borderColor);
            ctx.Batch.AddRect(boxRect.Right - stroke, boxRect.Y, stroke, boxRect.Height, borderColor);
        }
    }
}
