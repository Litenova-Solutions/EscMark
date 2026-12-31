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
/// Rider Islands-inspired floating surface style with rounded pane cards, soft drop shadows, and pill buttons.
/// </summary>
internal sealed class IslandsSurfaceStyle : ISurfaceStyle
{
    /// <summary>Shared singleton instance.</summary>
    public static IslandsSurfaceStyle Instance { get; } = new();

    /// <inheritdoc />
    public UiStyle Style => UiStyle.Islands;

    /// <inheritdoc />
    public SurfaceAccentSlots AccentSlots => SurfaceAccentSlots.Default;

    /// <inheritdoc />
    public bool HeavyBoxDrawing => false;

    /// <inheritdoc />
    public bool HasCardFrames => true;

    /// <inheritdoc />
    public bool HasRoundedButtons => true;

    /// <inheritdoc />
    public int PopupShadowOffsetX => 4;

    /// <inheritdoc />
    public int PopupShadowOffsetY => 5;

    /// <inheritdoc />
    public byte PopupShadowAlpha => 105;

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
        if (rect.IsVisible)
        {
            ctx.Batch.AddRoundedRect(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Island, ctx.Palette[ColorSlot.Background]);
        }
    }

    /// <inheritdoc />
    public void DrawPaneFrame(PaintContext ctx, PaneRect rect, bool isFocused, string title = "", string rightTag = "", int headerHeightPx = 0)
    {
        if (!rect.IsVisible)
        {
            return;
        }

        RgbaColor borderColor = isFocused
            ? ctx.Palette[ColorSlot.Border].Blend(ctx.Palette[ColorSlot.AccentBlue], 0.42f)
            : ctx.Palette[ColorSlot.Border];
        ctx.Batch.AddRoundedBorder(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Island, borderColor);
    }

    /// <inheritdoc />
    public void DrawPaneHeader(PaintContext ctx, PaneRect rect, int headerHeightPx, string title, string rightTag, bool isFocused)
    {
        FlatSurfaceStyle.DrawStandardPaneHeader(ctx, rect, headerHeightPx, title, rightTag, isFocused);
    }

    /// <inheritdoc />
    public void DrawButtonChrome(PaintContext ctx, PaneRect rect, bool isHovered, bool isActive, bool isPrimary, bool isDestructive = false)
    {
        FlatSurfaceStyle.ResolveButtonColors(ctx.Palette, isHovered, isActive, isPrimary, isDestructive, out RgbaColor bg, out RgbaColor border);
        ctx.Batch.AddRoundedRect(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Pill, bg);
        ctx.Batch.AddRoundedBorder(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Pill, border);
    }

    /// <inheritdoc />
    public void DrawSegmentedControlFrame(PaintContext ctx, PaneRect rect)
    {
        RgbaColor segBg = ctx.Palette[ColorSlot.Background].Blend(ctx.Palette[ColorSlot.Surface], 0.35f);
        ctx.Batch.AddRoundedRect(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Pill, segBg);
        ctx.Batch.AddRoundedBorder(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Pill, ctx.Palette[ColorSlot.Border]);
    }

    /// <inheritdoc />
    public void DrawSegmentedControlItem(PaintContext ctx, PaneRect rect, bool isActive, bool isHovered, bool isLastSegment)
    {
        FlatSurfaceStyle.DrawStandardSegmentedControlItem(ctx, rect, isActive, isHovered, isLastSegment);
    }

    /// <inheritdoc />
    public void DrawPopupFrame(PaintContext ctx, PaneRect rect, bool drawShadow = true)
    {
        if (drawShadow)
        {
            ctx.Batch.AddRoundedRect(
                rect.X + PopupShadowOffsetX,
                rect.Y + PopupShadowOffsetY,
                rect.Width,
                rect.Height,
                CornerRadiusKind.Island,
                new RgbaColor(0, 0, 0, PopupShadowAlpha));
            ctx.Flush();
            ctx.Batch.Reset();
        }

        ctx.Batch.AddRoundedRect(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Island, ctx.Palette[ColorSlot.Surface]);
        ctx.Batch.AddRoundedBorder(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Island, ctx.Palette[ColorSlot.Border]);
    }

    /// <inheritdoc />
    public void DrawModalFrame(PaintContext ctx, PaneRect rect, RgbaColor? borderOverride = null)
    {
        DrawPopupFrame(ctx, rect, drawShadow: true);
        if (borderOverride is { } border)
        {
            ctx.Batch.AddRoundedBorder(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Island, border);
        }
    }

    /// <inheritdoc />
    public void DrawStatusBarBackground(PaintContext ctx, PaneRect rect)
    {
    }

    /// <inheritdoc />
    public void DrawTopMenuBarBackground(PaintContext ctx, PaneRect rect)
    {
    }

    /// <inheritdoc />
    public void DrawDivider(PaintContext ctx, PaneRect rect)
    {
    }

    /// <inheritdoc />
    public void DrawScrollbar(PaintContext ctx, ScrollbarGeometry geometry, bool isHovered, bool isDragging)
    {
        FlatSurfaceStyle.DrawModernScrollbar(ctx, geometry, isHovered, isDragging);
    }
}
