using EscMark.Linux.Graphics;
using EscMark.Linux.Typography;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Finding;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Linux.Finding;

/// <summary>
/// Paints the floating top-right Find Bar with query input, match counter, case toggle, and navigation controls.
/// </summary>
internal sealed class FindBarPainter
{
    /// <summary>Paints the floating Find Bar if it is open and visible.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    public void Paint(PaintContext ctx)
    {
        IFindBarView findBar = ctx.FindBar;
        FindBarLayout fb = findBar.Layout;
        if (!fb.IsVisible)
        {
            return;
        }

        ctx.Batch.Reset();
        ctx.Style.DrawPopupFrame(ctx, fb.BoxRect, drawShadow: true);
        PaintQueryInput(ctx, findBar, fb.InputRect);
        PaintMatchCounter(ctx, findBar, fb.CountRect);

        FindBarControl? hovered = ctx.Chrome.Hover.FindBarControl;
        PaintToggleButton(ctx, fb.CaseButton, "Aa", findBar.MatchCase, hovered == FindBarControl.CaseToggle);
        PaintIconButton(ctx, fb.PrevButton, ChromeIcon.ChevronUp, hovered == FindBarControl.Previous);
        PaintIconButton(ctx, fb.NextButton, ChromeIcon.ChevronDown, hovered == FindBarControl.Next);
        PaintIconButton(ctx, fb.CloseButton, ChromeIcon.WindowClose, hovered == FindBarControl.Close);

        ctx.Flush();
    }

    private static void PaintQueryInput(PaintContext ctx, IFindBarView findBar, PaneRect inp)
    {
        RgbaColor border = findBar.IsInputFocused
            ? ctx.Palette[ColorSlot.AccentBlue]
            : ctx.Palette[ColorSlot.Border];
        if (ctx.Style.HasRoundedButtons)
        {
            ctx.Batch.AddRoundedRect(inp.X, inp.Y, inp.Width, inp.Height, CornerRadiusKind.Pill, ctx.Palette[ColorSlot.Background]);
            ctx.Batch.AddRoundedBorder(inp.X, inp.Y, inp.Width, inp.Height, CornerRadiusKind.Pill, border);
        }
        else
        {
            ctx.Batch.AddRect(inp, ctx.Palette[ColorSlot.Background]);
            DrawSharpOutline(ctx, inp, border);
        }

        string query = findBar.Query;
        float inputTextY = inp.Y + ((inp.Height - ctx.CellHeightPx) * 0.5f);
        int maxInputChars = Math.Max(4, (inp.Width - 14) / Math.Max(1, ctx.CellWidthPx));

        if (query.Length > 0)
        {
            ReadOnlySpan<char> visibleQuery = query.Length <= maxInputChars
                ? query.AsSpan()
                : query.AsSpan(query.Length - maxInputChars);
            float endX = ctx.Batch.DrawTextRun(visibleQuery, inp.X + 7, inputTextY, new TextStyle(ColorSlot.ForegroundBright), ctx.Palette);
            if (findBar.IsInputFocused)
            {
                ctx.Batch.AddRect(endX + 1, inp.Y + 4, 2, Math.Max(1, inp.Height - 8), ctx.Palette[ColorSlot.AccentBlue]);
            }
        }
        else
        {
            ctx.Batch.DrawTextRun("Find...", inp.X + 7, inputTextY, new TextStyle(ColorSlot.ForegroundMuted), ctx.Palette);
            if (findBar.IsInputFocused)
            {
                ctx.Batch.AddRect(inp.X + 7, inp.Y + 4, 2, Math.Max(1, inp.Height - 8), ctx.Palette[ColorSlot.AccentBlue]);
            }
        }
    }

    private static void PaintMatchCounter(PaintContext ctx, IFindBarView findBar, PaneRect countRect)
    {
        if (!findBar.IsActive)
        {
            return;
        }

        SearchResultSet previewResults = findBar.PreviewMatches;
        SearchResultSet editorResults = findBar.EditorMatches;
        bool useEditor = ctx.Chrome.Focus == PaneFocus.Editor && !editorResults.IsEmpty;
        SearchResultSet active = useEditor
            ? editorResults
            : !previewResults.IsEmpty
                ? previewResults
                : editorResults;

        int total = active.Matches.Count;
        int current = active.ActiveIndex + 1;
        string countLabel = total > 0 ? $"{current}/{total}" : "No results";
        ColorSlot countColor = total > 0 ? ColorSlot.ForegroundSecondary : ColorSlot.AccentRed;
        float countX = countRect.Right - (countLabel.Length * ctx.CellWidthPx) - 2;
        float countY = countRect.Y + ((countRect.Height - ctx.CellHeightPx) * 0.5f);
        ctx.Batch.DrawTextRun(
            TextTruncator.TruncateToWidth(countLabel, countRect.Width, ctx.CellWidthPx),
            Math.Max(countRect.X, countX),
            countY,
            new TextStyle(countColor),
            ctx.Palette);
    }

    private static void PaintToggleButton(PaintContext ctx, PaneRect r, string label, bool isActive, bool isHovered)
    {
        ctx.Style.DrawButtonChrome(ctx, r, isHovered, isActive, isPrimary: false);
        ColorSlot fgSlot = isActive
            ? ColorSlot.SelectionForeground
            : isHovered
                ? ColorSlot.ForegroundBright
                : ColorSlot.ForegroundSecondary;
        float tx = r.X + ((r.Width - (label.Length * ctx.CellWidthPx)) * 0.5f);
        float ty = r.Y + ((r.Height - ctx.CellHeightPx) * 0.5f);
        ctx.Batch.DrawTextRun(label, tx, ty, new TextStyle(fgSlot, Flags: isActive ? TextStyleFlags.Bold : TextStyleFlags.None), ctx.Palette);
    }

    private static void PaintIconButton(PaintContext ctx, PaneRect r, ChromeIcon icon, bool isHovered)
    {
        ctx.Style.DrawButtonChrome(ctx, r, isHovered, isActive: false, isPrimary: false);
        RgbaColor fg = isHovered ? ctx.Palette[ColorSlot.SelectionForeground] : ctx.Palette[ColorSlot.ForegroundSecondary];
        GlyphEntry glyph = ctx.Atlas.GetIcon(icon);
        float ix = MathF.Round(r.X + ((r.Width - glyph.Width) * 0.5f));
        float iy = MathF.Round(r.Y + ((r.Height - glyph.Height) * 0.5f));
        ctx.Batch.AddGlyph(ix, iy, glyph, fg);
    }

    private static void DrawSharpOutline(PaintContext ctx, PaneRect r, RgbaColor color)
    {
        ctx.Batch.AddRect(r.X, r.Y, r.Width, 1, color);
        ctx.Batch.AddRect(r.X, r.Bottom - 1, r.Width, 1, color);
        ctx.Batch.AddRect(r.X, r.Y, 1, r.Height, color);
        ctx.Batch.AddRect(r.Right - 1, r.Y, 1, r.Height, color);
    }
}
