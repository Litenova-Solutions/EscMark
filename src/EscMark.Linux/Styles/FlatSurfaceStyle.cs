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
/// Edge-to-edge modern flat surface style with 1px hairline borders, slim header strips, and sharp corners.
/// </summary>
internal sealed class FlatSurfaceStyle : ISurfaceStyle
{
    /// <summary>Shared singleton instance.</summary>
    public static FlatSurfaceStyle Instance { get; } = new();

    /// <inheritdoc />
    public UiStyle Style => UiStyle.Flat;

    /// <inheritdoc />
    public SurfaceAccentSlots AccentSlots => SurfaceAccentSlots.Default;

    /// <inheritdoc />
    public bool HeavyBoxDrawing => false;

    /// <inheritdoc />
    public bool HasCardFrames => false;

    /// <inheritdoc />
    public bool HasRoundedButtons => false;

    /// <inheritdoc />
    public int PopupShadowOffsetX => 3;

    /// <inheritdoc />
    public int PopupShadowOffsetY => 3;

    /// <inheritdoc />
    public byte PopupShadowAlpha => 110;

    /// <inheritdoc />
    public int GetBorderThicknessPx(int cellWidthPx) => 1;

    /// <inheritdoc />
    public int GetInnerClipInsetPx(int cellWidthPx) => 0;

    /// <inheritdoc />
    public RgbaColor GetBackdropColor(ColorPalette palette) => palette[ColorSlot.Background];

    /// <inheritdoc />
    public RgbaColor GetFrameBorderColor(ColorPalette palette) => palette[ColorSlot.Border];

    /// <inheritdoc />
    public void DrawPaneBackdrop(PaintContext ctx, PaneRect rect)
    {
    }

    /// <inheritdoc />
    public void DrawPaneFrame(PaintContext ctx, PaneRect rect, bool isFocused, string title = "", string rightTag = "", int headerHeightPx = 0)
    {
    }

    /// <inheritdoc />
    public void DrawPaneHeader(PaintContext ctx, PaneRect rect, int headerHeightPx, string title, string rightTag, bool isFocused)
    {
        DrawStandardPaneHeader(ctx, rect, headerHeightPx, title, rightTag, isFocused);
    }

    /// <inheritdoc />
    public void DrawButtonChrome(PaintContext ctx, PaneRect rect, bool isHovered, bool isActive, bool isPrimary, bool isDestructive = false)
    {
        ResolveButtonColors(ctx.Palette, isHovered, isActive, isPrimary, isDestructive, out RgbaColor bg, out RgbaColor border);
        ctx.Batch.AddRect(rect, bg);
        DrawSharpOutline(ctx.Batch, rect, 1, border);
    }

    /// <inheritdoc />
    public void DrawSegmentedControlFrame(PaintContext ctx, PaneRect rect)
    {
        RgbaColor segBg = ctx.Palette[ColorSlot.Background].Blend(ctx.Palette[ColorSlot.Surface], 0.35f);
        ctx.Batch.AddRect(rect, segBg);
        DrawSharpOutline(ctx.Batch, rect, 1, ctx.Palette[ColorSlot.Border]);
    }

    /// <inheritdoc />
    public void DrawSegmentedControlItem(PaintContext ctx, PaneRect rect, bool isActive, bool isHovered, bool isLastSegment)
    {
        DrawStandardSegmentedControlItem(ctx, rect, isActive, isHovered, isLastSegment);
    }

    /// <inheritdoc />
    public void DrawPopupFrame(PaintContext ctx, PaneRect rect, bool drawShadow = true)
    {
        if (drawShadow)
        {
            ctx.Batch.AddRect(rect.X + PopupShadowOffsetX, rect.Y + PopupShadowOffsetY, rect.Width, rect.Height, new RgbaColor(0, 0, 0, PopupShadowAlpha));
        }

        ctx.Batch.AddRect(rect, ctx.Palette[ColorSlot.Surface]);
        DrawSharpOutline(ctx.Batch, rect, 1, ctx.Palette[ColorSlot.Border]);
    }

    /// <inheritdoc />
    public void DrawModalFrame(PaintContext ctx, PaneRect rect, RgbaColor? borderOverride = null)
    {
        DrawPopupFrame(ctx, rect, drawShadow: true);
        if (borderOverride is { } border)
        {
            DrawSharpOutline(ctx.Batch, rect, 1, border);
        }
    }

    /// <inheritdoc />
    public void DrawStatusBarBackground(PaintContext ctx, PaneRect rect)
    {
        ctx.Batch.AddRect(rect, ctx.Palette[ColorSlot.Canvas]);
        ctx.Batch.AddRect(rect.X, rect.Y, rect.Width, 1, ctx.Palette[ColorSlot.Border]);
    }

    /// <inheritdoc />
    public void DrawTopMenuBarBackground(PaintContext ctx, PaneRect rect)
    {
        ctx.Batch.AddRect(rect, ctx.Palette[ColorSlot.Canvas]);
        ctx.Batch.AddRect(rect.X, rect.Bottom - 1, rect.Width, 1, ctx.Palette[ColorSlot.Border]);
    }

    /// <inheritdoc />
    public void DrawDivider(PaintContext ctx, PaneRect rect)
    {
        if (rect.IsVisible)
        {
            ctx.Batch.AddRect(rect, ctx.Palette[ColorSlot.Border]);
        }
    }

    /// <inheritdoc />
    public void DrawScrollbar(PaintContext ctx, ScrollbarGeometry geometry, bool isHovered, bool isDragging)
    {
        DrawModernScrollbar(ctx, geometry, isHovered, isDragging);
    }

    internal static void DrawSharpOutline(IGpuFrameBatch batch, PaneRect rect, int thickness, RgbaColor color)
    {
        int s = Math.Max(1, thickness);
        batch.AddRect(rect.X, rect.Y, rect.Width, s, color);
        batch.AddRect(rect.X, rect.Bottom - s, rect.Width, s, color);
        batch.AddRect(rect.X, rect.Y, s, rect.Height, color);
        batch.AddRect(rect.Right - s, rect.Y, s, rect.Height, color);
    }

    internal static void ResolveButtonColors(
        ColorPalette palette,
        bool isHovered,
        bool isActive,
        bool isPrimary,
        bool isDestructive,
        out RgbaColor bg,
        out RgbaColor border)
    {
        if (isPrimary)
        {
            bg = isHovered
                ? palette[ColorSlot.AccentBlue].Blend(palette[ColorSlot.ForegroundBright], 0.16f)
                : palette[ColorSlot.AccentBlue];
            border = isActive ? palette[ColorSlot.ForegroundBright] : bg;
            return;
        }

        if (isDestructive)
        {
            bg = isHovered ? palette[ColorSlot.AccentRed].WithAlpha(48) : palette[ColorSlot.Surface];
            border = isHovered || isActive ? palette[ColorSlot.AccentRed] : palette[ColorSlot.Border];
            return;
        }

        bg = isHovered ? palette[ColorSlot.SelectionBackground] : palette[ColorSlot.Surface];
        border = isActive ? palette[ColorSlot.AccentBlue] : palette[ColorSlot.Border];
    }

    internal static void DrawStandardPaneHeader(
        PaintContext ctx,
        PaneRect rect,
        int headerHeightPx,
        string title,
        string rightTag,
        bool isFocused)
    {
        int cellW = ctx.CellWidthPx;
        int cellH = ctx.CellHeightPx;
        ctx.Batch.AddRect(rect.X, rect.Y, rect.Width, headerHeightPx, ctx.Palette[ColorSlot.Canvas].Blend(ctx.Palette[ColorSlot.Background], 0.35f));
        ctx.Batch.AddRect(rect.X, rect.Y + headerHeightPx - 1, rect.Width, 1, ctx.Palette[ColorSlot.Border]);

        if (isFocused)
        {
            int barW = Math.Min(rect.Width, ((title.Length + 2) * cellW) + 16);
            ctx.Batch.AddRect(rect.X, rect.Y + headerHeightPx - 2, barW, 2, ctx.Palette[ColorSlot.AccentBlue]);
        }

        float textY = rect.Y + ((headerHeightPx - cellH) * 0.5f);
        int maxTitlePx = Math.Max(cellW * 6, rect.Width - ((rightTag.Length + 4) * cellW));
        ColorSlot titleSlot = isFocused ? ColorSlot.ForegroundBright : ColorSlot.ForegroundSecondary;
        TextStyleFlags flags = isFocused ? TextStyleFlags.Bold : TextStyleFlags.None;
        ctx.Batch.DrawTextRun(
            TextTruncator.TruncateToWidth(title, maxTitlePx, cellW),
            rect.X + 12,
            textY,
            new TextStyle(titleSlot, Flags: flags),
            ctx.Palette);

        if (rightTag.Length > 0 && rect.Width > (rightTag.Length + 12) * cellW)
        {
            float tagX = rect.Right - ((rightTag.Length + 1) * cellW) - 6;
            ctx.Batch.DrawTextRun(rightTag, tagX, textY, new TextStyle(ColorSlot.ForegroundMuted), ctx.Palette);
        }
    }

    internal static void DrawStandardSegmentedControlItem(
        PaintContext ctx,
        PaneRect rect,
        bool isActive,
        bool isHovered,
        bool isLastSegment)
    {
        if (isActive)
        {
            RgbaColor segBg = isHovered ? ctx.Palette[ColorSlot.SelectionBackground] : ctx.Palette[ColorSlot.Surface];
            ctx.Batch.AddRect(rect, segBg);
            ctx.Batch.AddRect(rect.X + 1, rect.Bottom - 2, Math.Max(1, rect.Width - 2), 2, ctx.Palette[ColorSlot.AccentBlue]);
        }
        else if (isHovered)
        {
            ctx.Batch.AddRect(rect, ctx.Palette[ColorSlot.Surface]);
        }

        if (!isLastSegment)
        {
            ctx.Batch.AddRect(rect.Right, rect.Y + 3, 1, Math.Max(1, rect.Height - 6), ctx.Palette[ColorSlot.Border].WithAlpha(180));
        }
    }

    internal static void DrawModernScrollbar(PaintContext ctx, ScrollbarGeometry geometry, bool isHovered, bool isDragging)
    {
        if (!geometry.IsVisible)
        {
            return;
        }

        if (isHovered || isDragging)
        {
            ctx.Batch.AddRect(
                geometry.TrackRect.X + 1,
                geometry.TrackRect.Y,
                Math.Max(4, geometry.TrackRect.Width - 2),
                geometry.TrackRect.Height,
                ctx.Palette[ColorSlot.Surface].WithAlpha(110));
        }

        int thumbWidth = isHovered || isDragging
            ? Math.Clamp((geometry.ThumbRect.Width * 2) / 3, 8, 12)
            : Math.Clamp(geometry.ThumbRect.Width / 2, 6, 9);
        int thumbX = geometry.ThumbRect.X + ((geometry.ThumbRect.Width - thumbWidth) / 2);
        RgbaColor thumbColor = isDragging
            ? ctx.Palette[ColorSlot.AccentBlue].WithAlpha(235)
            : isHovered
                ? ctx.Palette[ColorSlot.ForegroundSecondary].WithAlpha(220)
                : ctx.Palette[ColorSlot.Border].Blend(ctx.Palette[ColorSlot.ForegroundMuted], 0.45f);

        ctx.Batch.AddRect(thumbX, geometry.ThumbRect.Y, thumbWidth, geometry.ThumbRect.Height, thumbColor);
    }
}
