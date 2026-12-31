using EscMark.Linux.Graphics;
using EscMark.Linux.Typography;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Finding;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Linux.Finding;

/// <summary>
/// Paints the floating top-right Find Bar with query input, regex and case toggles, match counter, navigation, and optional replace row.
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

        FindBarControl? hovered = ctx.Chrome.Hover.FindBarControl;
        if (fb.ReplaceToggleButton.IsVisible)
        {
            PaintToggleButton(
                ctx,
                fb.ReplaceToggleButton,
                fb.IsReplaceVisible ? "v" : ">",
                fb.IsReplaceVisible,
                hovered == FindBarControl.ReplaceToggle);
        }

        PaintQueryInput(ctx, findBar, fb.InputRect);
        PaintMatchCounter(ctx, findBar, fb.CountRect);

        PaintToggleButton(ctx, fb.CaseButton, "Aa", findBar.MatchCase, hovered == FindBarControl.CaseToggle);
        if (fb.RegexButton.IsVisible)
        {
            PaintRegexButton(ctx, fb.RegexButton, findBar.UseRegex, findBar.HasInvalidRegex, hovered == FindBarControl.Regex);
        }

        PaintIconButton(ctx, fb.PrevButton, ChromeIcon.ChevronUp, hovered == FindBarControl.Previous);
        PaintIconButton(ctx, fb.NextButton, ChromeIcon.ChevronDown, hovered == FindBarControl.Next);
        PaintIconButton(ctx, fb.CloseButton, ChromeIcon.WindowClose, hovered == FindBarControl.Close);

        if (fb.IsReplaceVisible)
        {
            PaintReplaceInput(ctx, findBar, fb.ReplaceInputRect);
            if (fb.ReplaceOneButton.IsVisible)
            {
                PaintActionButton(ctx, fb.ReplaceOneButton, "Replace", hovered == FindBarControl.ReplaceOne);
            }

            if (fb.ReplaceAllButton.IsVisible)
            {
                PaintActionButton(ctx, fb.ReplaceAllButton, "All", hovered == FindBarControl.ReplaceAll);
            }
        }

        ctx.Flush();
    }

    private static void PaintQueryInput(PaintContext ctx, IFindBarView findBar, PaneRect inp)
    {
        RgbaColor border = findBar.HasInvalidRegex
            ? ctx.Palette[ColorSlot.AccentRed]
            : findBar.IsInputFocused
                ? ctx.Palette[ctx.Style.AccentSlots.InputFocusBorder]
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
                ctx.Batch.AddRect(endX + 1, inp.Y + 4, 2, Math.Max(1, inp.Height - 8), ctx.Palette[ctx.Style.AccentSlots.InputFocusBorder]);
            }
        }
        else
        {
            ctx.Batch.DrawTextRun("Find...", inp.X + 7, inputTextY, new TextStyle(ColorSlot.ForegroundMuted), ctx.Palette);
            if (findBar.IsInputFocused)
            {
                ctx.Batch.AddRect(inp.X + 7, inp.Y + 4, 2, Math.Max(1, inp.Height - 8), ctx.Palette[ctx.Style.AccentSlots.InputFocusBorder]);
            }
        }
    }

    private static void PaintReplaceInput(PaintContext ctx, IFindBarView findBar, PaneRect inp)
    {
        if (!inp.IsVisible)
        {
            return;
        }

        RgbaColor border = findBar.IsReplaceFocused
            ? ctx.Palette[ctx.Style.AccentSlots.InputFocusBorder]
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

        string replaceText = findBar.ReplaceText;
        float inputTextY = inp.Y + ((inp.Height - ctx.CellHeightPx) * 0.5f);
        int maxInputChars = Math.Max(4, (inp.Width - 14) / Math.Max(1, ctx.CellWidthPx));

        if (replaceText.Length > 0)
        {
            ReadOnlySpan<char> visibleText = replaceText.Length <= maxInputChars
                ? replaceText.AsSpan()
                : replaceText.AsSpan(replaceText.Length - maxInputChars);
            float endX = ctx.Batch.DrawTextRun(visibleText, inp.X + 7, inputTextY, new TextStyle(ColorSlot.ForegroundBright), ctx.Palette);
            if (findBar.IsReplaceFocused)
            {
                ctx.Batch.AddRect(endX + 1, inp.Y + 4, 2, Math.Max(1, inp.Height - 8), ctx.Palette[ctx.Style.AccentSlots.InputFocusBorder]);
            }
        }
        else
        {
            ctx.Batch.DrawTextRun("Replace...", inp.X + 7, inputTextY, new TextStyle(ColorSlot.ForegroundMuted), ctx.Palette);
            if (findBar.IsReplaceFocused)
            {
                ctx.Batch.AddRect(inp.X + 7, inp.Y + 4, 2, Math.Max(1, inp.Height - 8), ctx.Palette[ctx.Style.AccentSlots.InputFocusBorder]);
            }
        }
    }

    private static void PaintMatchCounter(PaintContext ctx, IFindBarView findBar, PaneRect countRect)
    {
        if (findBar.HasInvalidRegex)
        {
            const string errLabel = "Invalid regex";
            float errX = countRect.Right - (errLabel.Length * ctx.CellWidthPx) - 2;
            float errY = countRect.Y + ((countRect.Height - ctx.CellHeightPx) * 0.5f);
            ctx.Batch.DrawTextRun(
                TextTruncator.TruncateToWidth(errLabel, countRect.Width, ctx.CellWidthPx),
                Math.Max(countRect.X, errX),
                errY,
                new TextStyle(ColorSlot.AccentRed),
                ctx.Palette);
            return;
        }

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

    private static void PaintRegexButton(PaintContext ctx, PaneRect r, bool isActive, bool hasInvalidRegex, bool isHovered)
    {
        if (hasInvalidRegex)
        {
            RgbaColor border = ctx.Palette[ColorSlot.AccentRed];
            RgbaColor fill = ctx.Palette[ColorSlot.AccentRed].WithAlpha(isHovered ? (byte)95 : (byte)55);
            if (ctx.Style.HasRoundedButtons)
            {
                ctx.Batch.AddRoundedRect(r.X, r.Y, r.Width, r.Height, CornerRadiusKind.Pill, fill);
                ctx.Batch.AddRoundedBorder(r.X, r.Y, r.Width, r.Height, CornerRadiusKind.Pill, border);
            }
            else
            {
                ctx.Batch.AddRect(r, fill);
                DrawSharpOutline(ctx, r, border);
            }

            float rx = r.X + ((r.Width - (2 * ctx.CellWidthPx)) * 0.5f);
            float ry = r.Y + ((r.Height - ctx.CellHeightPx) * 0.5f);
            ctx.Batch.DrawTextRun(".*", rx, ry, new TextStyle(ColorSlot.AccentRed, Flags: TextStyleFlags.Bold), ctx.Palette);
            return;
        }

        PaintToggleButton(ctx, r, ".*", isActive, isHovered);
    }

    private static void PaintActionButton(PaintContext ctx, PaneRect r, string label, bool isHovered)
    {
        ctx.Style.DrawButtonChrome(ctx, r, isHovered, isActive: false, isPrimary: false);
        ColorSlot fgSlot = isHovered ? ColorSlot.ForegroundBright : ColorSlot.ForegroundPrimary;
        float tx = r.X + ((r.Width - (label.Length * ctx.CellWidthPx)) * 0.5f);
        float ty = r.Y + ((r.Height - ctx.CellHeightPx) * 0.5f);
        ctx.Batch.DrawTextRun(label, tx, ty, new TextStyle(fgSlot), ctx.Palette);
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
