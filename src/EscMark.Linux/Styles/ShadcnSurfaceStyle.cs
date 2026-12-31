using EscMark.Linux.Abstractions;
using EscMark.Linux.Abstractions.Styling;
using EscMark.Linux.Graphics;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Theming;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;

namespace EscMark.Linux.Styles;

/// <summary>
/// Monochrome shadcn/ui-inspired surface style with crisp bordered cards, badge headers, pill tabs, and high-contrast primary actions.
/// </summary>
internal sealed class ShadcnSurfaceStyle : ISurfaceStyle
{
    /// <summary>Shared singleton instance.</summary>
    public static ShadcnSurfaceStyle Instance { get; } = new();

    /// <inheritdoc />
    public UiStyle Style => UiStyle.Shadcn;

    /// <inheritdoc />
    public SurfaceAccentSlots AccentSlots => SurfaceAccentSlots.Monochrome;

    /// <inheritdoc />
    public bool HeavyBoxDrawing => false;

    /// <inheritdoc />
    public bool HasCardFrames => true;

    /// <inheritdoc />
    public bool HasRoundedButtons => true;

    /// <inheritdoc />
    public int PopupShadowOffsetX => 0;

    /// <inheritdoc />
    public int PopupShadowOffsetY => 4;

    /// <inheritdoc />
    public byte PopupShadowAlpha => 52;

    /// <inheritdoc />
    public int GetBorderThicknessPx(int cellWidthPx) => 1;

    /// <inheritdoc />
    public int GetInnerClipInsetPx(int cellWidthPx) => 2;

    /// <inheritdoc />
    public RgbaColor GetBackdropColor(ColorPalette palette) => palette[ColorSlot.Canvas];

    /// <inheritdoc />
    public RgbaColor GetFrameBorderColor(ColorPalette palette) => palette[ColorSlot.Border];

    /// <inheritdoc />
    public void DrawPaneBackdrop(PaintContext ctx, PaneRect rect)
    {
        if (!rect.IsVisible)
        {
            return;
        }

        byte shadowAlpha = ctx.Palette.IsLight ? (byte)16 : (byte)42;
        ctx.Batch.AddRoundedRect(rect.X, rect.Y + 1, rect.Width, rect.Height, CornerRadiusKind.Island, new RgbaColor(0, 0, 0, shadowAlpha));
        ctx.Flush();
        ctx.Batch.Reset();

        ctx.Batch.AddRoundedRect(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Island, ctx.Palette[ColorSlot.Background]);
    }

    /// <inheritdoc />
    public void DrawPaneFrame(PaintContext ctx, PaneRect rect, bool isFocused, string title = "", string rightTag = "", int headerHeightPx = 0)
    {
        if (!rect.IsVisible)
        {
            return;
        }

        RgbaColor borderColor = isFocused
            ? ctx.Palette[ColorSlot.Border].Blend(ctx.Palette[ColorSlot.ForegroundPrimary], ctx.Palette.IsLight ? 0.30f : 0.24f)
            : ctx.Palette[ColorSlot.Border];
        ctx.Batch.AddRoundedBorder(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Island, borderColor);
    }

    /// <inheritdoc />
    public void DrawPaneHeader(PaintContext ctx, PaneRect rect, int headerHeightPx, string title, string rightTag, bool isFocused)
    {
        int cellW = ctx.CellWidthPx;
        int cellH = ctx.CellHeightPx;
        ctx.Batch.AddRect(rect.X + 1, rect.Y + headerHeightPx - 1, Math.Max(1, rect.Width - 2), 1, ctx.Palette[ColorSlot.Border]);

        float textY = rect.Y + ((headerHeightPx - cellH) * 0.5f);
        bool showBadge = rightTag.Length > 0 && rect.Width > (rightTag.Length + 12) * cellW;
        int badgePadX = 8;
        int badgeW = showBadge ? (rightTag.Length * cellW) + (badgePadX * 2) : 0;
        int maxTitlePx = Math.Max(cellW * 6, rect.Width - (showBadge ? badgeW + 28 : 24));

        ColorSlot titleSlot = isFocused ? ColorSlot.ForegroundBright : ColorSlot.ForegroundSecondary;
        TextStyleFlags flags = isFocused ? TextStyleFlags.Bold : TextStyleFlags.None;
        ctx.Batch.DrawTextRun(
            TextTruncator.TruncateToWidth(title, maxTitlePx, cellW),
            rect.X + 14,
            textY,
            new TextStyle(titleSlot, Flags: flags),
            ctx.Palette);

        if (showBadge)
        {
            int badgeH = Math.Clamp(cellH + 2, 16, Math.Max(16, headerHeightPx - 6));
            int badgeX = rect.Right - badgeW - 10;
            int badgeY = rect.Y + ((headerHeightPx - badgeH) / 2);
            RgbaColor badgeBg = isFocused ? ctx.Palette[ColorSlot.Surface] : ctx.Palette[ColorSlot.Canvas];
            ctx.Batch.AddRoundedRect(badgeX, badgeY, badgeW, badgeH, CornerRadiusKind.Pill, badgeBg);
            ctx.Batch.AddRoundedBorder(badgeX, badgeY, badgeW, badgeH, CornerRadiusKind.Pill, ctx.Palette[ColorSlot.Border]);
            ctx.Batch.DrawTextRun(
                rightTag,
                badgeX + badgePadX,
                textY,
                new TextStyle(isFocused ? ColorSlot.ForegroundPrimary : ColorSlot.ForegroundMuted),
                ctx.Palette);
        }
    }

    /// <inheritdoc />
    public void DrawButtonChrome(PaintContext ctx, PaneRect rect, bool isHovered, bool isActive, bool isPrimary, bool isDestructive = false)
    {
        ResolveShadcnButtonColors(ctx.Palette, isHovered, isActive, isPrimary, isDestructive, out RgbaColor bg, out RgbaColor border);
        ctx.Batch.AddRoundedRect(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Pill, bg);
        ctx.Batch.AddRoundedBorder(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Pill, border);
    }

    /// <inheritdoc />
    public void DrawSegmentedControlFrame(PaintContext ctx, PaneRect rect)
    {
        ctx.Batch.AddRoundedRect(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Pill, ctx.Palette[ColorSlot.Surface]);
        ctx.Batch.AddRoundedBorder(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Pill, ctx.Palette[ColorSlot.Border]);
        ctx.Flush();
        ctx.Batch.Reset();
    }

    /// <inheritdoc />
    public void DrawSegmentedControlItem(PaintContext ctx, PaneRect rect, bool isActive, bool isHovered, bool isLastSegment)
    {
        _ = isLastSegment;
        int inset = 2;
        int pillW = Math.Max(1, rect.Width - (inset * 2));
        int pillH = Math.Max(1, rect.Height - (inset * 2));
        if (isActive)
        {
            ctx.Batch.AddRoundedRect(rect.X + inset, rect.Y + inset, pillW, pillH, CornerRadiusKind.Pill, ctx.Palette[ColorSlot.Background]);
            ctx.Batch.AddRoundedBorder(rect.X + inset, rect.Y + inset, pillW, pillH, CornerRadiusKind.Pill, ctx.Palette[ColorSlot.Border]);
        }
        else if (isHovered)
        {
            ctx.Batch.AddRoundedRect(rect.X + inset, rect.Y + inset, pillW, pillH, CornerRadiusKind.Pill, ctx.Palette[ColorSlot.Background].WithAlpha(120));
        }
    }

    /// <inheritdoc />
    public void DrawPopupFrame(PaintContext ctx, PaneRect rect, bool drawShadow = true)
    {
        if (drawShadow)
        {
            DrawLayeredShadow(ctx, rect, isModal: false);
        }

        ctx.Batch.AddRoundedRect(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Island, ctx.Palette[ColorSlot.Background]);
        ctx.Batch.AddRoundedBorder(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Island, ctx.Palette[ColorSlot.Border]);
    }

    /// <inheritdoc />
    public void DrawModalFrame(PaintContext ctx, PaneRect rect, RgbaColor? borderOverride = null)
    {
        DrawLayeredShadow(ctx, rect, isModal: true);
        ctx.Batch.AddRoundedRect(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Island, ctx.Palette[ColorSlot.Background]);
        ctx.Batch.AddRoundedBorder(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Island, borderOverride ?? ctx.Palette[ColorSlot.Border]);
    }

    /// <inheritdoc />
    public void DrawStatusBarBackground(PaintContext ctx, PaneRect rect)
    {
        ctx.Batch.AddRect(rect, ctx.Palette[ColorSlot.Background]);
        ctx.Batch.AddRect(rect.X, rect.Y, rect.Width, 1, ctx.Palette[ColorSlot.Border]);
    }

    /// <inheritdoc />
    public void DrawTopMenuBarBackground(PaintContext ctx, PaneRect rect)
    {
        ctx.Batch.AddRect(rect, ctx.Palette[ColorSlot.Background]);
        ctx.Batch.AddRect(rect.X, rect.Bottom - 1, rect.Width, 1, ctx.Palette[ColorSlot.Border]);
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

        int thumbWidth = isHovered || isDragging
            ? Math.Clamp((geometry.ThumbRect.Width * 2) / 3, 7, 10)
            : Math.Clamp(geometry.ThumbRect.Width / 2, 5, 7);
        int thumbX = geometry.ThumbRect.X + ((geometry.ThumbRect.Width - thumbWidth) / 2);
        RgbaColor thumbColor = isDragging
            ? ctx.Palette[ColorSlot.ForegroundPrimary].WithAlpha(210)
            : isHovered
                ? ctx.Palette[ColorSlot.ForegroundSecondary].WithAlpha(190)
                : ctx.Palette[ColorSlot.Border].Blend(ctx.Palette[ColorSlot.ForegroundMuted], 0.35f);

        ctx.Batch.AddRoundedRect(thumbX, geometry.ThumbRect.Y, thumbWidth, geometry.ThumbRect.Height, CornerRadiusKind.Pill, thumbColor);
    }

    private static void DrawLayeredShadow(PaintContext ctx, PaneRect rect, bool isModal)
    {
        bool isLight = ctx.Palette.IsLight;
        byte outerAlpha = isModal ? (isLight ? (byte)22 : (byte)64) : (isLight ? (byte)16 : (byte)48);
        byte innerAlpha = isModal ? (isLight ? (byte)32 : (byte)86) : (isLight ? (byte)24 : (byte)72);
        int outerSpread = isModal ? 4 : 2;
        int outerY = isModal ? 8 : 5;
        int innerY = isModal ? 3 : 2;

        ctx.Batch.AddRoundedRect(
            rect.X - outerSpread,
            rect.Y + outerY,
            rect.Width + (outerSpread * 2),
            rect.Height,
            CornerRadiusKind.Island,
            new RgbaColor(0, 0, 0, outerAlpha));
        ctx.Flush();
        ctx.Batch.Reset();

        ctx.Batch.AddRoundedRect(
            rect.X,
            rect.Y + innerY,
            rect.Width,
            rect.Height,
            CornerRadiusKind.Island,
            new RgbaColor(0, 0, 0, innerAlpha));
        ctx.Flush();
        ctx.Batch.Reset();
    }

    private static void ResolveShadcnButtonColors(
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
            RgbaColor primary = palette[ColorSlot.HighlightBackground];
            bg = isHovered ? primary.Blend(palette[ColorSlot.Background], 0.14f) : primary;
            border = bg;
            return;
        }

        if (isDestructive)
        {
            bg = isHovered ? palette[ColorSlot.AccentRed].WithAlpha(palette.IsLight ? (byte)24 : (byte)40) : palette[ColorSlot.Background];
            border = isHovered || isActive ? palette[ColorSlot.AccentRed] : palette[ColorSlot.Border];
            return;
        }

        if (isActive)
        {
            bg = palette[ColorSlot.Surface];
            border = palette[ColorSlot.Border].Blend(palette[ColorSlot.ForegroundPrimary], palette.IsLight ? 0.28f : 0.24f);
            return;
        }

        bg = isHovered ? palette[ColorSlot.Surface] : palette[ColorSlot.Background];
        border = isHovered
            ? palette[ColorSlot.Border].Blend(palette[ColorSlot.ForegroundMuted], 0.25f)
            : palette[ColorSlot.Border];
    }
}
