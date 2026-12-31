using EscMark.Linux.Graphics;
using EscMark.Linux.Typography;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Document.Tabs;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Linux.Chrome;

/// <summary>
/// Paints the multi-document tab strip, dirty markers, close buttons, and new-tab button in the active document header.
/// </summary>
internal sealed class TabStripPainter
{
    /// <summary>Creates a tab strip painter.</summary>
    public TabStripPainter()
    {
    }

    /// <summary>Paints the tab strip when multiple tabs are open, the active tab is untitled, or a tab control is hovered.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    public void Paint(PaintContext ctx)
    {
        IReadOnlyList<DocumentTabInfo> tabs = ctx.Document.Tabs;
        if (tabs.Count == 0)
        {
            return;
        }

        HoverState hover = ctx.Chrome.Hover;
        bool hasHover = hover.TabIndex is not null || hover.TabCloseIndex is not null || hover.NewTabButton;
        bool showFullStrip = tabs.Count > 1 || ctx.Document.IsUntitled || hasHover;
        if (!showFullStrip)
        {
            return;
        }

        PaneRect stripHost = ResolveStripHostRect(ctx, tabs[0].Bounds);
        if (!stripHost.IsVisible)
        {
            return;
        }

        using var clip = ClipScope.Enter(ctx, stripHost);
        ctx.Batch.Reset();

        if (tabs.Count > 1)
        {
            RgbaColor stripBg = ctx.Palette[ColorSlot.Canvas];
            ctx.Batch.AddRect(stripHost.X, stripHost.Y, stripHost.Width, Math.Max(1, stripHost.Height - 1), stripBg);
            ctx.Batch.AddRect(stripHost.X, stripHost.Bottom - 1, stripHost.Width, 1, ctx.Palette[ColorSlot.Border].WithAlpha(160));
        }

        int cellW = ctx.CellWidthPx;
        int cellH = ctx.CellHeightPx;
        RgbaColor activeIndicator = ctx.Palette[ctx.Style.AccentSlots.ActiveItemIndicator];
        RgbaColor tabHoverFill = ctx.Palette[ColorSlot.Surface].WithAlpha(160);
        RgbaColor activeFill = ctx.Palette[ColorSlot.Background];
        RgbaColor inactiveFill = ctx.Palette[ColorSlot.Surface].WithAlpha(90);
        RgbaColor borderColor = ctx.Palette[ColorSlot.Border].WithAlpha(140);

        for (int i = 0; i < tabs.Count; i++)
        {
            DocumentTabInfo tab = tabs[i];
            if (!tab.Bounds.IsVisible)
            {
                continue;
            }

            bool isHovered = hover.TabIndex == tab.Index;
            bool isCloseHovered = hover.TabCloseIndex == tab.Index;
            bool showFullTabChrome = tabs.Count > 1 || tab.IsUntitled || isHovered || isCloseHovered;

            if (showFullTabChrome)
            {
                PaintTab(
                    ctx,
                    tab,
                    isHovered,
                    isCloseHovered,
                    activeFill,
                    inactiveFill,
                    tabHoverFill,
                    borderColor,
                    activeIndicator,
                    cellW,
                    cellH);
            }
        }

        PaneRect newBtn = ctx.Document.NewTabButtonBounds;
        if (newBtn.IsVisible && (tabs.Count > 1 || ctx.Document.IsUntitled || hover.NewTabButton || hasHover))
        {
            PaintNewTabButton(ctx, newBtn, hover.NewTabButton);
        }

        ctx.Flush();
    }

    private static void PaintTab(
        PaintContext ctx,
        DocumentTabInfo tab,
        bool isHovered,
        bool isCloseHovered,
        RgbaColor activeFill,
        RgbaColor inactiveFill,
        RgbaColor hoverFill,
        RgbaColor borderColor,
        RgbaColor activeIndicator,
        int cellW,
        int cellH)
    {
        PaneRect b = tab.Bounds;
        RgbaColor fill = tab.IsActive
            ? activeFill
            : isHovered
                ? hoverFill
                : inactiveFill;

        if (ctx.Style.HasRoundedButtons)
        {
            ctx.Batch.AddRoundedRect(b.X, b.Y, b.Width, b.Height, CornerRadiusKind.Pill, fill);
            if (tab.IsActive)
            {
                ctx.Batch.AddRoundedBorder(b.X, b.Y, b.Width, b.Height, CornerRadiusKind.Pill, borderColor);
            }
        }
        else
        {
            ctx.Batch.AddRect(b, fill);
            if (tab.IsActive)
            {
                ctx.Batch.AddRect(b.X, b.Y, b.Width, 1, borderColor);
                ctx.Batch.AddRect(b.X, b.Y, 1, b.Height, borderColor);
                ctx.Batch.AddRect(b.Right - 1, b.Y, 1, b.Height, borderColor);
            }
        }

        if (tab.IsActive)
        {
            int barInset = ctx.Style.HasRoundedButtons ? 6 : 0;
            int barWidth = Math.Max(4, b.Width - (barInset * 2));
            ctx.Batch.AddRect(b.X + barInset, b.Bottom - 2, barWidth, 2, activeIndicator);
        }

        int textLeft = b.X + 8;
        int rightEdge = tab.CloseButtonBounds.IsVisible ? tab.CloseButtonBounds.X - 4 : b.Right - 6;

        if (tab.IsDirty)
        {
            int dotSize = Math.Clamp(cellH / 3, 5, 7);
            int dotY = b.Y + ((b.Height - dotSize) / 2);
            RgbaColor dotColor = ctx.Palette[ColorSlot.AccentYellow];
            if (ctx.Style.HasRoundedButtons)
            {
                ctx.Batch.AddRoundedRect(textLeft, dotY, dotSize, dotSize, CornerRadiusKind.Pill, dotColor);
            }
            else
            {
                ctx.Batch.AddRect(textLeft, dotY, dotSize, dotSize, dotColor);
            }

            textLeft += dotSize + 5;
        }

        int availWidth = Math.Max(cellW, rightEdge - textLeft);
        ReadOnlySpan<char> label = TextTruncator.TruncateToWidth(tab.Title, availWidth, cellW);
        ColorSlot fgSlot = tab.IsActive
            ? ColorSlot.ForegroundBright
            : isHovered
                ? ColorSlot.ForegroundPrimary
                : ColorSlot.ForegroundSecondary;
        TextStyleFlags flags = tab.IsActive ? TextStyleFlags.Bold : TextStyleFlags.None;
        float textY = b.Y + ((b.Height - cellH) * 0.5f);
        ctx.Batch.DrawTextRun(label, textLeft, textY, new TextStyle(fgSlot, Flags: flags), ctx.Palette);

        if (tab.CloseButtonBounds.IsVisible && (tab.IsActive || isHovered || isCloseHovered))
        {
            PaintCloseButton(ctx, tab.CloseButtonBounds, isCloseHovered, tab.IsActive);
        }
    }

    private static void PaintCloseButton(PaintContext ctx, PaneRect closeRect, bool isCloseHovered, bool isActiveTab)
    {
        if (isCloseHovered)
        {
            ctx.Style.DrawButtonChrome(ctx, closeRect, isHovered: true, isActive: false, isPrimary: false);
        }

        RgbaColor fg = isCloseHovered
            ? ctx.Palette[ColorSlot.ForegroundBright]
            : isActiveTab
                ? ctx.Palette[ColorSlot.ForegroundSecondary]
                : ctx.Palette[ColorSlot.ForegroundMuted];
        GlyphEntry glyph = ctx.Atlas.GetIcon(ChromeIcon.WindowClose);
        float ix = MathF.Round(closeRect.X + ((closeRect.Width - glyph.Width) * 0.5f));
        float iy = MathF.Round(closeRect.Y + ((closeRect.Height - glyph.Height) * 0.5f));
        ctx.Batch.AddGlyph(ix, iy, glyph, fg);
    }

    private static void PaintNewTabButton(PaintContext ctx, PaneRect btn, bool isHovered)
    {
        if (isHovered)
        {
            ctx.Style.DrawButtonChrome(ctx, btn, isHovered: true, isActive: false, isPrimary: false);
        }

        RgbaColor fg = isHovered
            ? ctx.Palette[ColorSlot.ForegroundBright]
            : ctx.Palette[ColorSlot.ForegroundSecondary];
        int arm = Math.Clamp(Math.Min(btn.Width, btn.Height) - 10, 8, 12);
        int thick = Math.Max(1, Math.Min(2, arm / 5));
        int cx = btn.X + (btn.Width / 2);
        int cy = btn.Y + (btn.Height / 2);
        ctx.Batch.AddRect(cx - (arm / 2), cy - (thick / 2), arm, thick, fg);
        ctx.Batch.AddRect(cx - (thick / 2), cy - (arm / 2), thick, arm, fg);
    }

    private static PaneRect ResolveStripHostRect(PaintContext ctx, PaneRect firstTabBounds)
    {
        IWorkspaceLayoutView layout = ctx.Layout;
        int headerH = layout.DocumentHeaderHeightPx;
        int inset = ctx.Style.GetInnerClipInsetPx(ctx.CellWidthPx);

        if (layout.EditorRect.IsVisible && ContainsVertically(layout.EditorRect, headerH, firstTabBounds))
        {
            return new PaneRect(
                layout.EditorRect.X + inset,
                layout.EditorRect.Y + inset,
                Math.Max(1, layout.EditorRect.Width - (inset * 2)),
                Math.Max(1, headerH - inset));
        }

        if (layout.PreviewRect.IsVisible && ContainsVertically(layout.PreviewRect, headerH, firstTabBounds))
        {
            return new PaneRect(
                layout.PreviewRect.X + inset,
                layout.PreviewRect.Y + inset,
                Math.Max(1, layout.PreviewRect.Width - (inset * 2)),
                Math.Max(1, headerH - inset));
        }

        return firstTabBounds.IsVisible
            ? new PaneRect(firstTabBounds.X - 4, firstTabBounds.Y - 2, layout.ViewportWidthPx, firstTabBounds.Height + 4)
            : PaneRect.Empty;
    }

    private static bool ContainsVertically(PaneRect pane, int headerH, PaneRect tab)
    {
        return tab.X >= pane.X
            && tab.X < pane.Right
            && tab.Y >= pane.Y
            && tab.Y < pane.Y + Math.Max(headerH + 4, 24);
    }
}
