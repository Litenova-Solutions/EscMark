using EscMark.Linux.Graphics;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Abstractions.Tables;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Finding;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;

namespace EscMark.Linux.Panes;

/// <summary>
/// Paints scrollable Markdown pipe table blocks inside the raw editor pane with framed containers, clipped rows, and horizontal scrollbars.
/// </summary>
internal sealed class EditorTableBlockPainter
{
    /// <summary>Paints all visible scrollable editor table blocks within <paramref name="bodyRect"/>.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="bodyRect">Clipped scrollable editor body rectangle.</param>
    public void Paint(PaintContext ctx, PaneRect bodyRect)
    {
        IEditorPaneView editor = ctx.Editor;
        IReadOnlyList<EditorTableRegion> tables = editor.Tables;
        if (!ctx.Appearance.ScrollEditorTables || tables.Count == 0 || editor.Buffer is not { } buffer)
        {
            return;
        }

        int cellW = ctx.CellWidthPx;
        int cellH = ctx.CellHeightPx;
        int padY = ctx.Layout.PanePaddingY;
        float editorScrollPx = editor.ScrollOffsetPx;
        IReadOnlyList<WrappedEditorRow> rows = editor.WrapRows;
        int firstRow = Math.Max(0, (int)MathF.Floor((editorScrollPx - padY) / cellH));
        int lastRow = Math.Min(rows.Count - 1, firstRow + (bodyRect.Height / cellH) + 3);

        (int cursorVisRow, int cursorVisCol) = editor.ToVisualPosition(editor.Cursor);
        TextSelection? sel = editor.Selection is { IsEmpty: false } s ? s : null;
        TextSelection? syncedFromPreview = sel is null ? editor.SyncedSelectionFromPreview : null;
        SearchResultSet? editorSearch = ctx.FindBar.IsActive ? ctx.FindBar.EditorMatches : null;
        int stroke = ctx.Style.GetBorderThicknessPx(cellW);
        RgbaColor borderColor = ctx.Style.GetFrameBorderColor(ctx.Palette);

        for (int i = 0; i < tables.Count; i++)
        {
            EditorTableRegion table = tables[i];
            if (editor.ComputeTableBounds(table) is not { } bounds)
            {
                continue;
            }

            PaneRect boxRect = bounds.BoxRect;
            if (boxRect.Bottom < bodyRect.Y - cellH || boxRect.Y > bodyRect.Bottom + cellH)
            {
                continue;
            }

            using (ClipScope.Enter(ctx, bodyRect))
            {
                ctx.Batch.Reset();
                DrawTableFrame(ctx, boxRect, borderColor, stroke);
                ctx.Flush();
            }

            PaneRect innerClip = IntersectRect(bounds.ContentClipRect, bodyRect);
            if (innerClip.IsVisible)
            {
                PaintTableRows(
                    ctx,
                    editor,
                    buffer,
                    table.Id,
                    bounds.ContentClipRect,
                    innerClip,
                    bodyRect.Y,
                    padY,
                    editorScrollPx,
                    rows,
                    firstRow,
                    lastRow,
                    cursorVisRow,
                    cursorVisCol,
                    sel,
                    syncedFromPreview,
                    editorSearch);
            }

            if (bounds.NeedsHorizontalScroll && bounds.HorizontalTrackRect.IsVisible && bounds.HorizontalThumbRect.IsVisible)
            {
                using (ClipScope.Enter(ctx, bodyRect))
                {
                    ctx.Batch.Reset();
                    PaintHorizontalScrollbar(ctx, editor, table.Id, bounds.HorizontalTrackRect, bounds.HorizontalThumbRect);
                    ctx.Flush();
                }
            }
        }
    }

    private static void DrawTableFrame(PaintContext ctx, PaneRect boxRect, RgbaColor borderColor, int stroke)
    {
        if (ctx.Style.HasCardFrames)
        {
            ctx.Batch.AddRoundedRect(
                boxRect.X,
                boxRect.Y,
                boxRect.Width,
                boxRect.Height,
                CornerRadiusKind.Island,
                ctx.Palette[ColorSlot.Surface].WithAlpha(95));
            ctx.Batch.AddRoundedBorder(
                boxRect.X,
                boxRect.Y,
                boxRect.Width,
                boxRect.Height,
                CornerRadiusKind.Island,
                borderColor);
            return;
        }

        if (stroke == 1)
        {
            ctx.Batch.AddRect(boxRect, ctx.Palette[ColorSlot.Surface].WithAlpha(75));
        }

        ctx.Batch.AddRect(boxRect.X, boxRect.Y, boxRect.Width, stroke, borderColor);
        ctx.Batch.AddRect(boxRect.X, boxRect.Bottom - stroke, boxRect.Width, stroke, borderColor);
        ctx.Batch.AddRect(boxRect.X, boxRect.Y, stroke, boxRect.Height, borderColor);
        ctx.Batch.AddRect(boxRect.Right - stroke, boxRect.Y, stroke, boxRect.Height, borderColor);
    }

    private static void PaintTableRows(
        PaintContext ctx,
        IEditorPaneView editor,
        IReadOnlyTextBuffer buffer,
        EditorTableId tableId,
        PaneRect contentClip,
        PaneRect innerClip,
        int bodyTop,
        int padY,
        float editorScrollPx,
        IReadOnlyList<WrappedEditorRow> rows,
        int firstRow,
        int lastRow,
        int cursorVisRow,
        int cursorVisCol,
        TextSelection? sel,
        TextSelection? syncedFromPreview,
        SearchResultSet? editorSearch)
    {
        using var clip = ClipScope.Enter(ctx, innerClip);
        ctx.Batch.Reset();

        int cellW = ctx.CellWidthPx;
        int cellH = ctx.CellHeightPx;
        int scrollX = editor.GetTableHorizontalScrollPx(tableId);
        int baseX = contentClip.X - scrollX;

        for (int rowIdx = firstRow; rowIdx <= lastRow; rowIdx++)
        {
            WrappedEditorRow row = rows[rowIdx];
            if (row.TableId != tableId || row.IsTableScrollbarRow)
            {
                continue;
            }

            float y = bodyTop + padY + (rowIdx * cellH) - editorScrollPx;
            if (y + cellH < innerClip.Y || y > innerClip.Bottom)
            {
                continue;
            }

            if (row.LogicalLine == editor.Cursor.Line)
            {
                ctx.Batch.AddRect(
                    contentClip.X,
                    y,
                    Math.Max(1, contentClip.Width),
                    cellH,
                    ctx.Palette[ColorSlot.Surface].WithAlpha(120));
            }

            ColumnRange? syncRange = EditorPanePainter.PaintSyncedSelection(ctx, row, syncedFromPreview, contentClip.X, baseX, y, cellW, cellH);
            ColumnRange? selRange = EditorPanePainter.PaintSelection(ctx, row, sel, baseX, y, cellW, cellH);
            EditorPanePainter.PaintSearchMatches(ctx, editorSearch, row, baseX, y, cellW, cellH);
            EditorPanePainter.PaintRowSpans(ctx, row, baseX, y, selRange, syncRange);

            if (rowIdx == cursorVisRow && ctx.Chrome.Focus == PaneFocus.Editor)
            {
                EditorPanePainter.PaintCursor(ctx, ctx.Chrome.Mode, buffer, editor.Cursor, baseX + (cursorVisCol * cellW), y, cellW, cellH);
            }
        }

        ctx.Flush();
    }

    private static void PaintHorizontalScrollbar(
        PaintContext ctx,
        IEditorPaneView editor,
        EditorTableId tableId,
        PaneRect hTrack,
        PaneRect hThumb)
    {
        bool isDraggingH = editor.DraggingTableScrollbarId == tableId;
        bool isHoveredH = ctx.Chrome.Hover.EditorTableScrollbarId == tableId;

        int barH = Math.Clamp(isHoveredH || isDraggingH ? 7 : 5, 4, Math.Max(4, hTrack.Height - 2));
        int barY = hTrack.Y + ((hTrack.Height - barH) / 2);

        ctx.Batch.AddRect(hTrack.X - 2, barY - 2, hTrack.Width + 4, barH + 4, ctx.Palette[ColorSlot.Background]);
        ctx.Batch.AddRect(hTrack.X, barY, hTrack.Width, barH, ctx.Palette[ColorSlot.Surface]);

        RgbaColor thumbColor = isDraggingH
            ? ctx.Palette[ColorSlot.AccentBlue]
            : isHoveredH
                ? ctx.Palette[ColorSlot.ForegroundSecondary]
                : ctx.Palette[ColorSlot.ForegroundMuted];

        if (ctx.Style.HasRoundedButtons)
        {
            ctx.Batch.AddRoundedRect(hThumb.X, barY, hThumb.Width, barH, CornerRadiusKind.Pill, thumbColor);
        }
        else
        {
            ctx.Batch.AddRect(hThumb.X, barY, hThumb.Width, barH, thumbColor);
        }
    }

    private static PaneRect IntersectRect(PaneRect a, PaneRect b)
    {
        int x = Math.Max(a.X, b.X);
        int y = Math.Max(a.Y, b.Y);
        int right = Math.Min(a.Right, b.Right);
        int bottom = Math.Min(a.Bottom, b.Bottom);
        return right > x && bottom > y ? new PaneRect(x, y, right - x, bottom - y) : PaneRect.Empty;
    }
}
