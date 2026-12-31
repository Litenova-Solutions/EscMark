using EscMark.Linux.Abstractions;
using EscMark.Linux.Graphics;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Linux.Dialogs;

/// <summary>
/// Paints the workspace-wide text search modal (<c>Ctrl+Shift+F</c>) with query options, match count, and scrollable results.
/// </summary>
internal sealed class WorkspaceSearchDialogPainter : IModalPainter
{
    private readonly ModalChromePainter _chrome;

    /// <summary>Creates a workspace search dialog painter.</summary>
    /// <param name="chrome">Shared modal chrome helpers.</param>
    public WorkspaceSearchDialogPainter(ModalChromePainter chrome)
    {
        ArgumentNullException.ThrowIfNull(chrome);
        _chrome = chrome;
    }

    /// <inheritdoc />
    public bool CanPaint(ActiveOverlay overlay)
        => overlay is ActiveOverlay.WorkspaceSearch;

    /// <inheritdoc />
    public void Paint(PaintContext ctx, ActiveOverlay overlay)
    {
        if (overlay is not ActiveOverlay.WorkspaceSearch search)
        {
            return;
        }

        PaneRect box = ModalChromePainter.ComputeDefaultModalRect(
            ctx.Layout.ViewportWidthPx,
            ctx.Layout.ViewportHeightPx);

        int cellW = ctx.CellWidthPx;
        int cellH = ctx.CellHeightPx;

        _chrome.BeginModal(ctx, box, "Search Workspace");

        int inputY = (int)(box.Y + (cellH * 2.3f));
        var inputRect = new PaneRect(box.X + 16, inputY - 4, box.Width - 32, cellH + 8);
        DrawQueryBox(ctx, inputRect, search.HasInvalidRegex);

        int badgeRight = inputRect.Right - 8;
        badgeRight = DrawStatusBadges(ctx, search, badgeRight, inputY, cellW, cellH);

        int maxQueryPx = Math.Max(cellW * 6, badgeRight - (inputRect.X + 16));
        string queryDisplay = search.Query.Length > 0 ? search.Query : "Search across workspace...";
        ColorSlot queryColor = search.Query.Length > 0 ? ColorSlot.ForegroundBright : ColorSlot.ForegroundMuted;
        ReadOnlySpan<char> truncatedQuery = TextTruncator.TruncateToWidth(queryDisplay, maxQueryPx, cellW);
        float textEndX = ctx.Batch.DrawTextRun(truncatedQuery, box.X + 24, inputY, new TextStyle(queryColor), ctx.Palette);

        if (search.Query.Length > 0)
        {
            ctx.Batch.AddRect(textEndX + 1, inputY, 2, cellH, ctx.Palette[ctx.Style.AccentSlots.InputFocusBorder]);
        }
        else
        {
            ctx.Batch.AddRect(box.X + 24, inputY, 2, cellH, ctx.Palette[ctx.Style.AccentSlots.InputFocusBorder]);
        }

        float footerLineY = box.Bottom - cellH - 18;
        float listTop = inputY + cellH + 16;
        int maxRows = Math.Max(1, (int)((footerLineY - listTop - 6) / cellH));
        int itemCount = search.Matches.Count;
        int scrollOffset = Math.Max(0, search.SelectedIndex - maxRows + 1);

        if (search.HasInvalidRegex)
        {
            ctx.Batch.DrawTextRun(
                "Invalid regular expression.",
                box.X + 24,
                listTop,
                new TextStyle(ColorSlot.AccentRed),
                ctx.Palette);
        }
        else if (itemCount == 0)
        {
            string emptyMsg = search.Query.Length == 0
                ? "Type a query to search all workspace files."
                : "No matching lines found.";
            ctx.Batch.DrawTextRun(
                emptyMsg,
                box.X + 24,
                listTop,
                new TextStyle(ColorSlot.ForegroundMuted),
                ctx.Palette);
        }
        else
        {
            PaintMatchRows(ctx, box, search, listTop, maxRows, scrollOffset, cellW, cellH);
        }

        _chrome.DrawFooterDivider(ctx, box, (int)footerLineY);
        const string footerHint = "Up/Down select  Enter open  Alt+C case  Alt+R regex  Esc close";
        ReadOnlySpan<char> clippedHint = TextTruncator.TruncateToWidth(footerHint, box.Width - 36, cellW);
        ctx.Batch.DrawTextRun(
            clippedHint,
            box.X + 20,
            footerLineY + 9,
            new TextStyle(ColorSlot.ForegroundMuted),
            ctx.Palette);

        ctx.Flush();
    }

    private void DrawQueryBox(PaintContext ctx, PaneRect inputRect, bool hasInvalidRegex)
    {
        if (!hasInvalidRegex)
        {
            _chrome.DrawInputBox(ctx, inputRect);
            return;
        }

        RgbaColor border = ctx.Palette[ColorSlot.AccentRed];
        if (ctx.Style.HasRoundedButtons)
        {
            ctx.Batch.AddRoundedRect(inputRect.X, inputRect.Y, inputRect.Width, inputRect.Height, CornerRadiusKind.Pill, ctx.Palette[ColorSlot.Surface]);
            ctx.Batch.AddRoundedBorder(inputRect.X, inputRect.Y, inputRect.Width, inputRect.Height, CornerRadiusKind.Pill, border);
        }
        else
        {
            ctx.Batch.AddRect(inputRect, ctx.Palette[ColorSlot.Surface]);
            ctx.Batch.AddRect(inputRect.X, inputRect.Y, inputRect.Width, 1, border);
            ctx.Batch.AddRect(inputRect.X, inputRect.Bottom - 1, inputRect.Width, 1, border);
            ctx.Batch.AddRect(inputRect.X, inputRect.Y, 1, inputRect.Height, border);
            ctx.Batch.AddRect(inputRect.Right - 1, inputRect.Y, 1, inputRect.Height, border);
        }
    }

    private static int DrawStatusBadges(
        PaintContext ctx,
        ActiveOverlay.WorkspaceSearch search,
        int rightEdge,
        int inputY,
        int cellW,
        int cellH)
    {
        string countLabel = search.HasInvalidRegex
            ? "Invalid regex"
            : search.Matches.Count == 1
                ? "1 match"
                : $"{search.Matches.Count} matches";
        ColorSlot countColor = search.HasInvalidRegex ? ColorSlot.AccentRed : ColorSlot.ForegroundMuted;
        int countW = countLabel.Length * cellW;
        int countX = rightEdge - countW;
        ctx.Batch.DrawTextRun(countLabel, countX, inputY, new TextStyle(countColor), ctx.Palette);
        rightEdge = countX - 10;

        if (search.UseRegex)
        {
            rightEdge = DrawBadge(
                ctx,
                ".*",
                rightEdge,
                inputY,
                cellW,
                cellH,
                search.HasInvalidRegex ? ColorSlot.AccentRed : ColorSlot.AccentBlue);
        }

        if (search.MatchCase)
        {
            rightEdge = DrawBadge(ctx, "Aa", rightEdge, inputY, cellW, cellH, ColorSlot.AccentBlue);
        }

        return rightEdge;
    }

    private static int DrawBadge(
        PaintContext ctx,
        string text,
        int rightEdge,
        int inputY,
        int cellW,
        int cellH,
        ColorSlot accent)
    {
        int badgeW = (text.Length * cellW) + 8;
        int badgeX = rightEdge - badgeW;
        var rect = new PaneRect(badgeX, inputY - 1, badgeW, cellH + 2);
        RgbaColor fill = ctx.Palette[accent].WithAlpha(55);
        if (ctx.Style.HasRoundedButtons)
        {
            ctx.Batch.AddRoundedRect(rect.X, rect.Y, rect.Width, rect.Height, CornerRadiusKind.Pill, fill);
        }
        else
        {
            ctx.Batch.AddRect(rect, fill);
        }

        ctx.Batch.DrawTextRun(text, badgeX + 4, inputY, new TextStyle(accent, Flags: TextStyleFlags.Bold), ctx.Palette);
        return badgeX - 6;
    }

    private static void PaintMatchRows(
        PaintContext ctx,
        PaneRect box,
        ActiveOverlay.WorkspaceSearch search,
        float listTop,
        int maxRows,
        int scrollOffset,
        int cellW,
        int cellH)
    {
        int itemCount = search.Matches.Count;
        for (int row = 0; row < maxRows && scrollOffset + row < itemCount; row++)
        {
            int idx = scrollOffset + row;
            WorkspaceSearchMatch match = search.Matches[idx];
            float rowY = listTop + (row * cellH);
            bool selected = idx == search.SelectedIndex;

            if (selected)
            {
                var rowRect = new PaneRect(box.X + 16, (int)rowY, box.Width - 32, cellH);
                RgbaColor rowBg = ctx.Palette[ctx.Style.AccentSlots.FocusedRowBackground];
                if (ctx.Style.HasRoundedButtons)
                {
                    ctx.Batch.AddRoundedRect(rowRect.X, rowRect.Y, rowRect.Width, rowRect.Height, CornerRadiusKind.Pill, rowBg);
                }
                else
                {
                    ctx.Batch.AddRect(rowRect, rowBg);
                }
            }

            string location = $"{match.RelativePath}:{match.LineNumber}";
            int maxRowPx = Math.Max(cellW * 8, box.Width - 48);
            int maxLocPx = Math.Min(maxRowPx / 2, location.Length * cellW);
            ReadOnlySpan<char> locSpan = TextTruncator.TruncateToWidth(location, maxLocPx, cellW);

            ColorSlot locFg = selected
                ? ctx.Style.AccentSlots.FocusedRowForeground
                : ColorSlot.AccentCyan;
            TextStyleFlags flags = selected ? TextStyleFlags.Bold : TextStyleFlags.None;
            float nextX = ctx.Batch.DrawTextRun(locSpan, box.X + 24, rowY, new TextStyle(locFg, Flags: flags), ctx.Palette);

            string preview = match.LinePreview.Trim();
            if (preview.Length > 0)
            {
                float previewX = nextX + (cellW * 2);
                int availPx = (int)(box.Right - 24 - previewX);
                if (availPx > cellW)
                {
                    ColorSlot previewFg = selected
                        ? ctx.Style.AccentSlots.FocusedRowForeground
                        : ColorSlot.ForegroundPrimary;
                    ReadOnlySpan<char> previewSpan = TextTruncator.TruncateToWidth(preview, availPx, cellW);
                    ctx.Batch.DrawTextRun(previewSpan, previewX, rowY, new TextStyle(previewFg), ctx.Palette);
                }
            }
        }
    }
}
