using EscMark.Linux.Abstractions;
using EscMark.Linux.Abstractions.Styling;
using EscMark.Linux.Graphics;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;
using EscMark.Workbench.Abstractions.Theming;

namespace EscMark.Linux.Styles;

/// <summary>
/// Classic terminal UI surface style with thick box-drawing pane frames, embedded border titles, and zero rounding.
/// </summary>
internal sealed class ClassicTuiSurfaceStyle : ISurfaceStyle
{
    /// <summary>Shared singleton instance.</summary>
    public static ClassicTuiSurfaceStyle Instance { get; } = new();

    /// <inheritdoc />
    public UiStyle Style => UiStyle.ClassicTui;

    /// <inheritdoc />
    public SurfaceAccentSlots AccentSlots => SurfaceAccentSlots.Default;

    /// <inheritdoc />
    public bool HeavyBoxDrawing => true;

    /// <inheritdoc />
    public bool HasCardFrames => false;

    /// <inheritdoc />
    public bool HasRoundedButtons => false;

    /// <inheritdoc />
    public int PopupShadowOffsetX => 0;

    /// <inheritdoc />
    public int PopupShadowOffsetY => 0;

    /// <inheritdoc />
    public byte PopupShadowAlpha => 0;

    /// <inheritdoc />
    public int GetBorderThicknessPx(int cellWidthPx) => Math.Max(2, (int)MathF.Round(cellWidthPx / 6f));

    /// <inheritdoc />
    public int GetInnerClipInsetPx(int cellWidthPx) => GetBorderThicknessPx(cellWidthPx) + 1;

    /// <inheritdoc />
    public RgbaColor GetBackdropColor(ColorPalette palette) => palette[ColorSlot.Background];

    /// <inheritdoc />
    public RgbaColor GetFrameBorderColor(ColorPalette palette)
        => palette[ColorSlot.Border].Blend(palette[ColorSlot.ForegroundMuted], 0.35f);

    /// <inheritdoc />
    public void DrawPaneBackdrop(PaintContext ctx, PaneRect rect)
    {
    }

    /// <inheritdoc />
    public void DrawPaneFrame(PaintContext ctx, PaneRect rect, bool isFocused, string title = "", string rightTag = "", int headerHeightPx = 0)
    {
        if (!rect.IsVisible)
        {
            return;
        }

        int cellW = ctx.CellWidthPx;
        int cellH = ctx.CellHeightPx;
        int stroke = GetBorderThicknessPx(cellW);
        RgbaColor borderColor = isFocused ? ctx.Palette[ColorSlot.AccentCyan] : GetFrameBorderColor(ctx.Palette);
        int topLineY = rect.Y + Math.Max(2, (headerHeightPx - stroke) / 2);
        int textY = rect.Y + Math.Max(0, (headerHeightPx - cellH) / 2);

        ctx.Batch.AddRect(rect.X, topLineY, stroke, Math.Max(1, rect.Bottom - topLineY), borderColor);
        ctx.Batch.AddRect(rect.Right - stroke, topLineY, stroke, Math.Max(1, rect.Bottom - topLineY), borderColor);
        ctx.Batch.AddRect(rect.X, rect.Bottom - stroke, rect.Width, stroke, borderColor);

        int curX = DrawFrameLeadAndTitle(ctx, rect, stroke, topLineY, textY, title, rightTag, isFocused, borderColor);
        DrawFrameTagAndTrail(ctx, rect, stroke, topLineY, textY, curX, rightTag, isFocused, borderColor);
    }

    /// <inheritdoc />
    public void DrawPaneHeader(PaintContext ctx, PaneRect rect, int headerHeightPx, string title, string rightTag, bool isFocused)
    {
    }

    /// <inheritdoc />
    public void DrawButtonChrome(PaintContext ctx, PaneRect rect, bool isHovered, bool isActive, bool isPrimary, bool isDestructive = false)
    {
        FlatSurfaceStyle.ResolveButtonColors(ctx.Palette, isHovered, isActive, isPrimary, isDestructive, out RgbaColor bg, out RgbaColor border);
        ctx.Batch.AddRect(rect, bg);
        int stroke = isActive && !isPrimary && !isDestructive ? GetBorderThicknessPx(ctx.CellWidthPx) : 1;
        FlatSurfaceStyle.DrawSharpOutline(ctx.Batch, rect, stroke, border);
    }

    /// <inheritdoc />
    public void DrawSegmentedControlFrame(PaintContext ctx, PaneRect rect)
    {
        RgbaColor segBg = ctx.Palette[ColorSlot.Background].Blend(ctx.Palette[ColorSlot.Surface], 0.35f);
        ctx.Batch.AddRect(rect, segBg);
        FlatSurfaceStyle.DrawSharpOutline(ctx.Batch, rect, GetBorderThicknessPx(ctx.CellWidthPx), GetFrameBorderColor(ctx.Palette));
    }

    /// <inheritdoc />
    public void DrawSegmentedControlItem(PaintContext ctx, PaneRect rect, bool isActive, bool isHovered, bool isLastSegment)
    {
        FlatSurfaceStyle.DrawStandardSegmentedControlItem(ctx, rect, isActive, isHovered, isLastSegment);
    }

    /// <inheritdoc />
    public void DrawPopupFrame(PaintContext ctx, PaneRect rect, bool drawShadow = true)
    {
        ctx.Batch.AddRect(rect, ctx.Palette[ColorSlot.Background]);
        FlatSurfaceStyle.DrawSharpOutline(ctx.Batch, rect, GetBorderThicknessPx(ctx.CellWidthPx), ctx.Palette[ColorSlot.AccentCyan]);
    }

    /// <inheritdoc />
    public void DrawModalFrame(PaintContext ctx, PaneRect rect, RgbaColor? borderOverride = null)
    {
        ctx.Batch.AddRect(rect, ctx.Palette[ColorSlot.Background]);
        RgbaColor border = borderOverride ?? ctx.Palette[ColorSlot.AccentCyan];
        FlatSurfaceStyle.DrawSharpOutline(ctx.Batch, rect, GetBorderThicknessPx(ctx.CellWidthPx), border);
    }

    /// <inheritdoc />
    public void DrawStatusBarBackground(PaintContext ctx, PaneRect rect)
    {
        ctx.Batch.AddRect(rect, ctx.Palette[ColorSlot.Background]);
        ctx.Batch.AddRect(rect.X, rect.Y, rect.Width, GetBorderThicknessPx(ctx.CellWidthPx), GetFrameBorderColor(ctx.Palette));
    }

    /// <inheritdoc />
    public void DrawTopMenuBarBackground(PaintContext ctx, PaneRect rect)
    {
        int stroke = GetBorderThicknessPx(ctx.CellWidthPx);
        ctx.Batch.AddRect(rect, ctx.Palette[ColorSlot.Background]);
        ctx.Batch.AddRect(rect.X, rect.Bottom - stroke, rect.Width, stroke, GetFrameBorderColor(ctx.Palette));
    }

    /// <inheritdoc />
    public void DrawDivider(PaintContext ctx, PaneRect rect)
    {
    }

    /// <inheritdoc />
    public void DrawScrollbar(PaintContext ctx, ScrollbarGeometry geometry, bool isHovered, bool isDragging)
    {
        if (!geometry.IsVisible)
        {
            return;
        }

        int thumbWidth = Math.Clamp(geometry.ThumbRect.Width / 3, 4, 6);
        int thumbX = geometry.ThumbRect.X + ((geometry.ThumbRect.Width - thumbWidth) / 2);
        RgbaColor thumbColor = isDragging
            ? ctx.Palette[ColorSlot.AccentCyan].WithAlpha(235)
            : isHovered
                ? ctx.Palette[ColorSlot.AccentCyan].WithAlpha(220)
                : ctx.Palette[ColorSlot.ForegroundMuted];

        ctx.Batch.AddRect(thumbX, geometry.ThumbRect.Y, thumbWidth, geometry.ThumbRect.Height, thumbColor);
    }

    private static int DrawFrameLeadAndTitle(
        PaintContext ctx,
        PaneRect rect,
        int stroke,
        int topLineY,
        int textY,
        string title,
        string rightTag,
        bool isFocused,
        RgbaColor borderColor)
    {
        int cellW = ctx.CellWidthPx;
        int leadW = Math.Max(10, cellW);
        int curX = rect.X;
        ctx.Batch.AddRect(curX, topLineY, Math.Min(leadW, rect.Width), stroke, borderColor);
        curX += leadW;

        int rightTagBlockW = rightTag.Length > 0 && rect.Width > ((rightTag.Length + 10) * cellW)
            ? (rightTag.Length * cellW) + (cellW * 2)
            : 0;
        int maxTitlePx = Math.Max(cellW * 4, rect.Width - leadW - rightTagBlockW - (cellW * 3));
        ReadOnlySpan<char> truncatedTitle = TextTruncator.TruncateToWidth(title, maxTitlePx, cellW);
        if (!truncatedTitle.IsEmpty)
        {
            int titleStartX = curX + (cellW / 2);
            ColorSlot titleSlot = isFocused ? ColorSlot.AccentCyan : ColorSlot.ForegroundPrimary;
            ctx.Batch.DrawTextRun(truncatedTitle, titleStartX, textY, new TextStyle(titleSlot, Flags: TextStyleFlags.Bold), ctx.Palette);
            curX = titleStartX + (truncatedTitle.Length * cellW) + (cellW / 2);
        }

        return curX;
    }

    private static void DrawFrameTagAndTrail(
        PaintContext ctx,
        PaneRect rect,
        int stroke,
        int topLineY,
        int textY,
        int curX,
        string rightTag,
        bool isFocused,
        RgbaColor borderColor)
    {
        int cellW = ctx.CellWidthPx;
        int rightLimit = rect.Right;
        if (rightTag.Length > 0 && rect.Width > ((rightTag.Length + 10) * cellW))
        {
            int trailW = Math.Max(10, cellW);
            int tagTextW = rightTag.Length * cellW;
            int tagStartX = rightLimit - trailW - tagTextW - (cellW / 2);
            int midEndX = tagStartX - (cellW / 2);
            if (midEndX > curX)
            {
                ctx.Batch.AddRect(curX, topLineY, midEndX - curX, stroke, borderColor);
            }

            ColorSlot tagSlot = isFocused ? ColorSlot.ForegroundSecondary : ColorSlot.ForegroundMuted;
            ctx.Batch.DrawTextRun(rightTag, tagStartX, textY, new TextStyle(tagSlot), ctx.Palette);

            int trailStartX = tagStartX + tagTextW + (cellW / 2);
            if (rightLimit > trailStartX)
            {
                ctx.Batch.AddRect(trailStartX, topLineY, rightLimit - trailStartX, stroke, borderColor);
            }
        }
        else if (rightLimit > curX)
        {
            ctx.Batch.AddRect(curX, topLineY, rightLimit - curX, stroke, borderColor);
        }
    }
}
