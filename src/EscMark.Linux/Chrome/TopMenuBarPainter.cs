using EscMark.Linux.Graphics;
using EscMark.Linux.Typography;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Finding;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Linux.Chrome;

/// <summary>
/// Paints the integrated top menu bar, right-aligned cursor readout, and custom borderless window control buttons.
/// </summary>
internal sealed class TopMenuBarPainter
{
    /// <summary>Paints the top menu bar if visible in the current layout.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    public void Paint(PaintContext ctx)
    {
        PaneRect menuBar = ctx.Layout.TopBarRect;
        if (!menuBar.IsVisible)
        {
            return;
        }

        IChromeView chrome = ctx.Chrome;
        ChromeLayoutSnapshot snapshot = chrome.Snapshot;
        int cellW = ctx.CellWidthPx;
        int cellH = ctx.CellHeightPx;
        ctx.Style.DrawTopMenuBarBackground(ctx, menuBar);

        IReadOnlyList<MenuHeader> headers = snapshot.MenuHeaders;
        for (int i = 0; i < headers.Count; i++)
        {
            MenuHeader header = headers[i];
            PaneRect bounds = header.Bounds;
            bool isOpen = chrome.OpenMenuId == header.Id;
            bool isHovered = chrome.Hover.MenuId == header.Id;

            if (isOpen || isHovered)
            {
                RgbaColor bg = isOpen
                    ? ctx.Palette[ctx.Style.AccentSlots.MenuHighlightBackground]
                    : ctx.Palette[ColorSlot.Surface];
                FillChromeBox(ctx, bounds, bg);
            }

            ColorSlot textSlot = isOpen ? ctx.Style.AccentSlots.MenuHighlightForeground : ColorSlot.ForegroundPrimary;
            TextStyleFlags flags = isOpen ? TextStyleFlags.Bold : TextStyleFlags.None;
            float textY = bounds.Y + ((bounds.Height - cellH) * 0.5f);
            ctx.Batch.DrawTextRun(header.Group.Title, bounds.X + cellW, textY, new TextStyle(textSlot, Flags: flags), ctx.Palette);
        }

        Span<char> rightPosBuf = stackalloc char[64];
        ReadOnlySpan<char> rightPos = FormatRightStatus(ctx, rightPosBuf);
        int posRightEdge = snapshot.TopBarControlsStartX;
        if (!rightPos.IsEmpty)
        {
            int posW = rightPos.Length * cellW;
            int posLeftEdge = posRightEdge - posW - 8;
            if (posLeftEdge > snapshot.TopBarMenusEndX + 20)
            {
                float textY = menuBar.Y + ((menuBar.Height - cellH) * 0.5f);
                ctx.Batch.DrawTextRun(rightPos, posLeftEdge + 4, textY, new TextStyle(ColorSlot.ForegroundMuted), ctx.Palette);
            }
        }

        if (!ctx.Appearance.UseNativeWindowFrame)
        {
            IReadOnlyList<ChromeButton> winBtns = snapshot.WindowButtons;
            for (int i = 0; i < winBtns.Count; i++)
            {
                PaintWindowButton(ctx, winBtns[i]);
            }
        }
    }

    private static void PaintWindowButton(PaintContext ctx, ChromeButton button)
    {
        PaneRect r = button.Bounds;
        bool isHovered = Equals(ctx.Chrome.Hover.WindowButton, button);

        RgbaColor fg = ctx.Palette[ColorSlot.ForegroundSecondary];
        if (isHovered)
        {
            bool isClose = button.Command is WindowCommand.Close;
            RgbaColor hoverBg = isClose
                ? ctx.Palette[ColorSlot.AccentRed]
                : ctx.Palette[ColorSlot.Surface];
            FillChromeBox(ctx, r, hoverBg);
            fg = isClose
                ? new RgbaColor(255, 255, 255)
                : ctx.Palette[ColorSlot.ForegroundBright];
        }

        if (button.Icon is { } icon)
        {
            GlyphEntry glyph = ctx.Atlas.GetIcon(icon);
            float ix = MathF.Round(r.X + ((r.Width - glyph.Width) * 0.5f));
            float iy = MathF.Round(r.Y + ((r.Height - glyph.Height) * 0.5f));
            ctx.Batch.AddGlyph(ix, iy, glyph, fg);
        }
    }

    private static void FillChromeBox(PaintContext ctx, PaneRect rect, RgbaColor fill)
    {
        if (ctx.Style.HasRoundedButtons)
        {
            ctx.Batch.AddRoundedRect(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Pill, fill);
        }
        else
        {
            ctx.Batch.AddRect(rect, fill);
        }
    }

    private static ReadOnlySpan<char> FormatRightStatus(PaintContext ctx, Span<char> destination)
    {
        if (ctx.Chrome.Focus == PaneFocus.Editor && ctx.Editor.Buffer is { } text)
        {
            return destination.TryWrite($"Ln {ctx.Editor.Cursor.Line + 1}/{text.LineCount}, Col {ctx.Editor.Cursor.Column + 1}", out int written)
                ? destination[..written]
                : [];
        }

        int lineCount = ctx.Document.Layout.Lines.Count;
        if (lineCount > 0)
        {
            int topLine = Math.Clamp(ctx.Preview.LineMetrics.FindLineAtY(ctx.Preview.ScrollOffsetPx) + 1, 1, lineCount);
            if (ctx.FindBar.IsActive)
            {
                SearchResultSet results = ctx.FindBar.PreviewMatches;
                return destination.TryWrite($"[{results.ActiveIndex + 1}/{results.Matches.Count}]  Ln {topLine}/{lineCount}", out int written)
                    ? destination[..written]
                    : [];
            }

            return destination.TryWrite($"Ln {topLine}/{lineCount}", out int written2)
                ? destination[..written2]
                : [];
        }

        return [];
    }
}
