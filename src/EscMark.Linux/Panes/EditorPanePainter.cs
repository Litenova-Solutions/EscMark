using EscMark.Linux.Abstractions;
using EscMark.Linux.Graphics;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Finding;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;

namespace EscMark.Linux.Panes;

/// <summary>
/// Paints the raw soft-wrapped Markdown editor pane including gutter numbers, selections, search highlights, cursor, and table format pills.
/// </summary>
internal sealed class EditorPanePainter : IPanePainter
{
    private readonly TableFormatButtonPainter _tableFormatPainter;
    private readonly EditorTableBlockPainter _tableBlockPainter;

    /// <summary>Creates an editor pane painter.</summary>
    /// <param name="tableFormatPainter">Inline table format button painter.</param>
    /// <param name="tableBlockPainter">Scrollable editor table block painter.</param>
    public EditorPanePainter(TableFormatButtonPainter tableFormatPainter, EditorTableBlockPainter tableBlockPainter)
    {
        ArgumentNullException.ThrowIfNull(tableFormatPainter);
        ArgumentNullException.ThrowIfNull(tableBlockPainter);
        _tableFormatPainter = tableFormatPainter;
        _tableBlockPainter = tableBlockPainter;
    }

    /// <inheritdoc />
    public void Paint(PaintContext ctx, PaneRect rect)
    {
        IEditorPaneView editor = ctx.Editor;
        if (editor.Buffer is not { } buffer)
        {
            return;
        }

        int inset = ctx.Style.GetInnerClipInsetPx(ctx.CellWidthPx);
        var innerRect = new PaneRect(rect.X + inset, rect.Y + inset, Math.Max(1, rect.Width - (inset * 2)), Math.Max(1, rect.Height - (inset * 2)));
        int headerH = ctx.Layout.DocumentHeaderHeightPx;
        int bodyTop = rect.Y + headerH;
        int bodyHeight = Math.Max(1, rect.Height - headerH - inset);

        if (headerH > 0)
        {
            using (ClipScope.Enter(ctx, innerRect))
            {
                ctx.Batch.Reset();
                ctx.Style.DrawPaneHeader(ctx, rect, headerH, TextTruncator.FormatDocumentTitle(ctx.Document), "Markdown", ctx.Chrome.Focus == PaneFocus.Editor);
                ctx.Flush();
            }
        }

        var bodyRect = new PaneRect(rect.X + Math.Max(1, inset), bodyTop, Math.Max(1, rect.Width - (Math.Max(1, inset) * 2)), bodyHeight);
        using (ClipScope.Enter(ctx, bodyRect))
        {
            ctx.Batch.Reset();
            PaintRows(ctx, editor, buffer, rect, bodyTop, bodyHeight);
            ctx.Flush();
        }

        _tableBlockPainter.Paint(ctx, bodyRect);

        if (editor.ComputeScrollbarGeometry() is { } scrollbar)
        {
            using (ClipScope.Enter(ctx, bodyRect))
            {
                ctx.Batch.Reset();
                ctx.Style.DrawScrollbar(
                    ctx,
                    scrollbar,
                    ctx.Chrome.Hover.Scrollbar == PaneFocus.Editor,
                    editor.IsScrollbarDragging);
                ctx.Flush();
            }
        }

        _tableFormatPainter.Paint(ctx, new PaneRect(rect.X, bodyTop, rect.Width, bodyHeight));
    }

    private static void PaintRows(
        PaintContext ctx,
        IEditorPaneView editor,
        IReadOnlyTextBuffer buffer,
        PaneRect rect,
        int bodyTop,
        int bodyHeight)
    {
        int cellW = ctx.CellWidthPx;
        int cellH = ctx.CellHeightPx;
        int padY = ctx.Layout.PanePaddingY;
        bool showLineNumbers = ctx.Appearance.ShowLineNumbers;
        int gutterDividerX = showLineNumbers
            ? rect.X + ctx.Layout.GetGutterDividerOffsetPx(buffer.LineCount)
            : rect.X;
        int textStartX = rect.X + ctx.Layout.EditorTextStartOffsetPx;

        int horizontalScrollPx = !ctx.Appearance.EditorWordWrap ? editor.HorizontalScrollCols * cellW : 0;
        int scrolledTextStartX = textStartX - horizontalScrollPx;
        int textClipLeft = showLineNumbers ? gutterDividerX + 1 : rect.X + 1;
        var textClipRect = new PaneRect(textClipLeft, bodyTop, Math.Max(1, rect.Right - textClipLeft - 1), bodyHeight);

        if (showLineNumbers)
        {
            ctx.Batch.AddRect(gutterDividerX, bodyTop + 2, 1, Math.Max(1, bodyHeight - 4), ctx.Palette[ColorSlot.Border].WithAlpha(135));
        }

        float editorScrollPx = editor.ScrollOffsetPx;
        IReadOnlyList<WrappedEditorRow> rows = editor.WrapRows;
        int firstRow = Math.Max(0, (int)MathF.Floor((editorScrollPx - padY) / cellH));
        int lastRow = Math.Min(rows.Count - 1, firstRow + (bodyHeight / cellH) + 3);

        (int cursorVisRow, int cursorVisCol) = editor.ToVisualPosition(editor.Cursor);
        TextSelection? sel = editor.Selection is { IsEmpty: false } s ? s : null;
        TextSelection? syncedFromPreview = sel is null ? editor.SyncedSelectionFromPreview : null;
        SearchResultSet? editorSearch = ctx.FindBar.IsActive ? ctx.FindBar.EditorMatches : null;

        for (int rowIdx = firstRow; rowIdx <= lastRow; rowIdx++)
        {
            float y = bodyTop + padY + (rowIdx * cellH) - editorScrollPx;
            if (y + cellH < bodyTop || y > rect.Bottom)
            {
                continue;
            }

            WrappedEditorRow row = rows[rowIdx];
            if (row.IsTableScrollbarRow)
            {
                continue;
            }

            bool isCursorLine = row.LogicalLine == editor.Cursor.Line;
            if (showLineNumbers && row.IsFirstRowOfLine)
            {
                RgbaColor numColor = isCursorLine ? ctx.Palette[ColorSlot.ForegroundSecondary] : ctx.Palette[ColorSlot.GutterText];
                ctx.Batch.DrawGutterNumber(row.LogicalLine + 1, gutterDividerX - 8, y, numColor);
            }
        }

        ctx.Flush();

        using (ClipScope.Enter(ctx, textClipRect))
        {
            ctx.Batch.Reset();
            for (int rowIdx = firstRow; rowIdx <= lastRow; rowIdx++)
            {
                float y = bodyTop + padY + (rowIdx * cellH) - editorScrollPx;
                if (y + cellH < bodyTop || y > rect.Bottom)
                {
                    continue;
                }

                WrappedEditorRow row = rows[rowIdx];
                if (row.IsTableScrollbarRow || (ctx.Appearance.ScrollEditorTables && row.TableId is not null))
                {
                    continue;
                }

                bool isCursorLine = row.LogicalLine == editor.Cursor.Line;
                if (isCursorLine)
                {
                    int hlLeft = showLineNumbers ? gutterDividerX + 1 : rect.X + 2;
                    ctx.Batch.AddRect(hlLeft, y, Math.Max(1, rect.Right - hlLeft - 2), cellH, ctx.Palette[ColorSlot.Surface].WithAlpha(120));
                }

                int syncBarX = showLineNumbers ? gutterDividerX + 2 : rect.X + 4;
                ColumnRange? syncRange = PaintSyncedSelection(ctx, row, syncedFromPreview, syncBarX, scrolledTextStartX, y, cellW, cellH);
                ColumnRange? selRange = PaintSelection(ctx, row, sel, scrolledTextStartX, y, cellW, cellH);
                PaintSearchMatches(ctx, editorSearch, row, scrolledTextStartX, y, cellW, cellH);
                PaintRowSpans(ctx, row, scrolledTextStartX, y, selRange, syncRange);

                if (rowIdx == cursorVisRow && ctx.Chrome.Focus == PaneFocus.Editor)
                {
                    PaintCursor(ctx, ctx.Chrome.Mode, buffer, editor.Cursor, scrolledTextStartX + (cursorVisCol * cellW), y, cellW, cellH);
                }
            }

            ctx.Flush();
        }
    }

    internal static void PaintRowSpans(
        PaintContext ctx,
        WrappedEditorRow row,
        int textStartX,
        float y,
        ColumnRange? selRange,
        ColumnRange? syncRange)
    {
        float x = textStartX;
        int colCursor = 0;
        ReadOnlySpan<StyledSpan> spans = row.Spans.Span;
        for (int i = 0; i < spans.Length; i++)
        {
            StyledSpan span = spans[i];
            int spanEnd = colCursor + span.Length;
            bool overlaps = (selRange is { IsEmpty: false } s && spanEnd > s.StartColumn && colCursor < s.EndColumn)
                || (syncRange is { IsEmpty: false } p && spanEnd > p.StartColumn && colCursor < p.EndColumn);
            x = ctx.Batch.DrawTextRun(span.TextSpan, x, y, span.Style, ctx.Palette, suppressBackground: overlaps);
            colCursor = spanEnd;
        }
    }

    internal static void PaintCursor(
        PaintContext ctx,
        SessionMode mode,
        IReadOnlyTextBuffer buffer,
        TextPosition pos,
        float cursorX,
        float y,
        int cellW,
        int cellH)
    {
        if (mode == SessionMode.EditInsert)
        {
            ctx.Batch.AddRect(cursorX, y + 1, Math.Max(2f, cellW * 0.2f), cellH - 2, ctx.Palette[ColorSlot.AccentBlue]);
            return;
        }

        ctx.Batch.AddRect(cursorX, y, cellW, cellH, ctx.Palette[ColorSlot.HighlightBackground]);
        string fullLine = buffer.Lines[pos.Line];
        if (pos.Column < fullLine.Length)
        {
            ctx.Batch.DrawTextRun(fullLine.AsSpan(pos.Column, 1), cursorX, y, new TextStyle(ColorSlot.HighlightForeground), ctx.Palette);
        }
    }

    internal static ColumnRange? PaintSyncedSelection(
        PaintContext ctx,
        WrappedEditorRow row,
        TextSelection? syncedFromPreview,
        int syncBarX,
        int textStartX,
        float y,
        int cellW,
        int cellH)
    {
        if (syncedFromPreview is not { } pSync || row.LogicalLine < pSync.Start.Line || row.LogicalLine > pSync.End.Line)
        {
            return null;
        }

        int rowEnd = row.StartColumn + row.Length;
        int selStart = row.LogicalLine == pSync.Start.Line ? Math.Max(row.StartColumn, pSync.Start.Column) : row.StartColumn;
        int selEnd = row.LogicalLine == pSync.End.Line ? Math.Min(rowEnd, pSync.End.Column) : rowEnd;
        if (selEnd <= selStart)
        {
            return null;
        }

        int localStart = selStart - row.StartColumn;
        int localEnd = selEnd - row.StartColumn;
        ctx.Batch.AddRect(syncBarX, y, 3, cellH, ctx.Palette[ColorSlot.AccentBlue].WithAlpha(200));
        ctx.Batch.AddRect(textStartX + (localStart * cellW), y, (localEnd - localStart) * cellW, cellH, ctx.Palette[ColorSlot.AccentBlue].WithAlpha(92));
        return new ColumnRange(localStart, localEnd);
    }

    internal static ColumnRange? PaintSelection(
        PaintContext ctx,
        WrappedEditorRow row,
        TextSelection? sel,
        int textStartX,
        float y,
        int cellW,
        int cellH)
    {
        if (sel is not { } activeSel)
        {
            return null;
        }

        int rowStart = row.StartColumn;
        int selStart;
        int selEnd;
        if (activeSel.IsBox)
        {
            if (row.LogicalLine < activeSel.MinLine || row.LogicalLine > activeSel.MaxLine)
            {
                return null;
            }

            int rowEnd = rowStart + Math.Max(row.Length, activeSel.MaxColumn - rowStart);
            selStart = Math.Max(rowStart, activeSel.MinColumn);
            selEnd = Math.Min(rowEnd, activeSel.MaxColumn);
        }
        else
        {
            if (row.LogicalLine < activeSel.Start.Line || row.LogicalLine > activeSel.End.Line)
            {
                return null;
            }

            int rowEnd = rowStart + row.Length;
            selStart = row.LogicalLine == activeSel.Start.Line ? Math.Max(rowStart, activeSel.Start.Column) : rowStart;
            selEnd = row.LogicalLine == activeSel.End.Line ? Math.Min(rowEnd, activeSel.End.Column) : Math.Max(rowEnd, selStart + 1);
        }

        if (selEnd <= selStart)
        {
            return null;
        }

        int localStart = selStart - rowStart;
        int localEnd = selEnd - rowStart;
        ctx.Batch.AddRect(textStartX + (localStart * cellW), y, (localEnd - localStart) * cellW, cellH, ctx.Palette.TextSelectionTint);
        return new ColumnRange(localStart, localEnd);
    }

    internal static void PaintSearchMatches(
        PaintContext ctx,
        SearchResultSet? searchResults,
        WrappedEditorRow row,
        int textStartX,
        float y,
        int cellW,
        int cellH)
    {
        if (searchResults is not { IsEmpty: false } results)
        {
            return;
        }

        SearchMatch? activeMatch = results.ActiveMatch;
        int rowStart = row.StartColumn;
        int rowEnd = rowStart + row.Length;
        IReadOnlyList<SearchMatch> matches = results.Matches;
        int targetLine = row.LogicalLine;
        int lo = 0;
        int hi = matches.Count;
        while (lo < hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            if (matches[mid].Line < targetLine)
            {
                lo = mid + 1;
            }
            else
            {
                hi = mid;
            }
        }

        for (int i = lo; i < matches.Count; i++)
        {
            SearchMatch match = matches[i];
            if (match.Line != targetLine)
            {
                break;
            }

            int mStart = Math.Max(rowStart, match.StartColumn);
            int mEnd = Math.Min(rowEnd, match.StartColumn + match.Length);
            if (mEnd > mStart)
            {
                bool isCurrent = activeMatch is { } cur && cur == match;
                RgbaColor fill = isCurrent ? ctx.Palette[ColorSlot.AccentOrange].WithAlpha(115) : ctx.Palette.SearchMatchTint;
                ctx.Batch.AddRect(textStartX + ((mStart - rowStart) * cellW), y, (mEnd - mStart) * cellW, cellH, fill);
            }
        }
    }
}
