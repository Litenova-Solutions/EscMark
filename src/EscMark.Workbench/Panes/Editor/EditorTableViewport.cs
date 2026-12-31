using EscMark.Markdown.Abstractions.Tables;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;
using EscMark.Workbench.Documents.Wrapping;
using EscMark.Workbench.Layout;

namespace EscMark.Workbench.Panes.Editor;

/// <summary>
/// Manages per-table horizontal scroll offsets, scrollbar dragging, wheel scrolling, and caret-visibility scrolling
/// for scrollable Markdown table blocks in the raw editor pane.
/// </summary>
internal sealed class EditorTableViewport
{
    private readonly Dictionary<EditorTableId, float> _scrollX = [];
    private int _dragOffsetX;

    /// <summary>Identifier of the editor table whose horizontal scrollbar is being dragged, if any.</summary>
    public EditorTableId? DraggingScrollbarId { get; private set; }

    /// <summary>Resets all per-table horizontal scroll offsets and drag state.</summary>
    public void Reset()
    {
        _scrollX.Clear();
        DraggingScrollbarId = null;
        _dragOffsetX = 0;
    }

    /// <summary>Returns the current horizontal scroll offset in physical pixels for <paramref name="tableId"/>.</summary>
    public float GetScrollX(EditorTableId tableId)
        => _scrollX.TryGetValue(tableId, out float px) ? px : 0f;

    /// <summary>Returns the maximum horizontal scroll offset in physical pixels for a table.</summary>
    public float GetMaxScrollX(int maxContentColumns, int contentClipWidthPx, int cellWidthPx)
        => Math.Max(0f, ((maxContentColumns + 2) * cellWidthPx) - contentClipWidthPx);

    /// <summary>Computes outer box, content clip, and horizontal scrollbar bounds for <paramref name="table"/>.</summary>
    public EditorTableVisualBounds ComputeVisualBounds(
        EditorTableRegion table,
        EditorWrapMap wrap,
        WorkspaceLayout layout,
        float editorScrollPx,
        int sourceLineCount,
        bool showLineNumbers)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(wrap);
        ArgumentNullException.ThrowIfNull(layout);

        int cellW = layout.CellWidthPx;
        int cellH = layout.CellHeightPx;
        int textOffset = layout.GetTextStartOffsetPx(sourceLineCount, showLineNumbers);

        int boxLeftX = layout.EditorRect.X + textOffset - 6;
        int boxRightX = Math.Max(
            boxLeftX + (cellW * 12),
            layout.EditorRect.Right - layout.ScrollbarTrackWidthPx - layout.ScrollbarRightInsetPx - 6);

        int contentLeftX = layout.EditorRect.X + textOffset;
        int contentRightX = Math.Max(contentLeftX + cellW, boxRightX - 6);
        int contentWidth = Math.Max(1, contentRightX - contentLeftX);

        (int firstVisRow, int lastContentVisRow, int lastBlockVisRow, int maxContentCols) = wrap.GetTableVisualRowRange(table);
        int bodyTop = layout.EditorRect.Y + layout.DocumentHeaderHeightPx + layout.PanePaddingY - (int)editorScrollPx;

        int boxTopY = bodyTop + (firstVisRow * cellH) - 2;
        int boxBottomY = bodyTop + ((lastBlockVisRow + 1) * cellH) + 2;
        PaneRect boxRect = new(boxLeftX, boxTopY, Math.Max(1, boxRightX - boxLeftX), Math.Max(1, boxBottomY - boxTopY));

        int clipTopY = bodyTop + (firstVisRow * cellH);
        int clipBottomY = bodyTop + ((lastContentVisRow + 1) * cellH);
        PaneRect contentClipRect = new(contentLeftX, clipTopY, contentWidth, Math.Max(1, clipBottomY - clipTopY));

        bool needsScroll = maxContentCols * cellW > contentClipRect.Width;
        float maxScroll = GetMaxScrollX(maxContentCols, contentClipRect.Width, cellW);
        float currentScroll = Math.Clamp(GetScrollX(table.Id), 0f, maxScroll);
        if (MathF.Abs(currentScroll - GetScrollX(table.Id)) > 0.01f)
        {
            _scrollX[table.Id] = currentScroll;
        }

        PaneRect trackRect = PaneRect.Empty;
        PaneRect thumbRect = PaneRect.Empty;
        if (needsScroll && lastBlockVisRow > lastContentVisRow && contentClipRect.Width > 32)
        {
            int footerY = bodyTop + (lastBlockVisRow * cellH);
            int trackX = boxLeftX + 8;
            int trackW = Math.Max(24, boxRect.Width - 16);
            int trackH = Math.Max(10, cellH - 4);
            int trackY = footerY + ((cellH - trackH) / 2);
            PaneRect candidateTrack = new(trackX, trackY, trackW, trackH);

            ScrollbarGeometry sb = ScrollbarGeometry.ComputeHorizontal(
                candidateTrack,
                currentScroll,
                maxScroll,
                contentClipRect.Width,
                (maxContentCols + 2) * cellW);
            if (sb.IsVisible)
            {
                trackRect = sb.TrackRect;
                thumbRect = sb.ThumbRect;
            }
        }

        return new EditorTableVisualBounds
        {
            BoxRect = boxRect,
            ContentClipRect = contentClipRect,
            HorizontalTrackRect = trackRect,
            HorizontalThumbRect = thumbRect,
            MaxContentColumns = maxContentCols,
            NeedsHorizontalScroll = needsScroll,
        };
    }

    /// <summary>Hit-tests horizontal scrollbars for scrollable editor tables at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public EditorTableId? HitTestScrollbar(
        IReadOnlyList<EditorTableRegion> tables,
        EditorWrapMap wrap,
        WorkspaceLayout layout,
        float editorScrollPx,
        int sourceLineCount,
        bool showLineNumbers,
        int x,
        int y)
    {
        ArgumentNullException.ThrowIfNull(tables);
        for (int i = 0; i < tables.Count; i++)
        {
            EditorTableVisualBounds bounds = ComputeVisualBounds(tables[i], wrap, layout, editorScrollPx, sourceLineCount, showLineNumbers);
            if (bounds.NeedsHorizontalScroll && bounds.HorizontalTrackRect.Contains(x, y))
            {
                return tables[i].Id;
            }
        }

        return null;
    }

    /// <summary>Attempts to start dragging the horizontal scrollbar for <paramref name="table"/>.</summary>
    public bool TryStartScrollbarDrag(
        EditorTableRegion table,
        EditorWrapMap wrap,
        WorkspaceLayout layout,
        float editorScrollPx,
        int sourceLineCount,
        bool showLineNumbers,
        int x,
        int y)
    {
        EditorTableVisualBounds bounds = ComputeVisualBounds(table, wrap, layout, editorScrollPx, sourceLineCount, showLineNumbers);
        if (!bounds.NeedsHorizontalScroll || !bounds.HorizontalTrackRect.Contains(x, y))
        {
            return false;
        }

        DraggingScrollbarId = table.Id;
        if (bounds.HorizontalThumbRect.Contains(x, y))
        {
            _dragOffsetX = x - bounds.HorizontalThumbRect.X;
        }
        else
        {
            _dragOffsetX = bounds.HorizontalThumbRect.Width / 2;
            UpdateScrollbarDrag(table, wrap, layout, editorScrollPx, sourceLineCount, showLineNumbers, x);
        }

        return true;
    }

    /// <summary>Updates horizontal scroll offset while dragging the editor table scrollbar thumb.</summary>
    public bool UpdateScrollbarDrag(
        EditorTableRegion table,
        EditorWrapMap wrap,
        WorkspaceLayout layout,
        float editorScrollPx,
        int sourceLineCount,
        bool showLineNumbers,
        int x)
    {
        EditorTableVisualBounds bounds = ComputeVisualBounds(table, wrap, layout, editorScrollPx, sourceLineCount, showLineNumbers);
        if (DraggingScrollbarId != table.Id || !bounds.HorizontalTrackRect.IsVisible)
        {
            return false;
        }

        int travel = Math.Max(1, bounds.HorizontalTrackRect.Width - bounds.HorizontalThumbRect.Width);
        float thumbLeft = Math.Clamp(x - _dragOffsetX - bounds.HorizontalTrackRect.X, 0f, travel);
        float maxScroll = GetMaxScrollX(bounds.MaxContentColumns, bounds.ContentClipRect.Width, layout.CellWidthPx);
        return SetScrollX(table.Id, (thumbLeft / travel) * maxScroll, maxScroll);
    }

    /// <summary>Ends any active editor table horizontal scrollbar drag.</summary>
    public void EndScrollbarDrag()
    {
        DraggingScrollbarId = null;
        _dragOffsetX = 0;
    }

    /// <summary>Attempts to scroll a hovered wide editor table horizontally from wheel input.</summary>
    public bool TryScrollByWheel(
        IReadOnlyList<EditorTableRegion> tables,
        EditorWrapMap wrap,
        WorkspaceLayout layout,
        float editorScrollPx,
        int sourceLineCount,
        bool showLineNumbers,
        int x,
        int y,
        float deltaY,
        float deltaX,
        KeyModifiers modifiers)
    {
        bool wantsHorizontal = modifiers.HasFlag(KeyModifiers.Shift) || MathF.Abs(deltaX) > 0.01f;
        if (!wantsHorizontal)
        {
            return false;
        }

        int cellW = layout.CellWidthPx;
        for (int i = 0; i < tables.Count; i++)
        {
            EditorTableRegion table = tables[i];
            EditorTableVisualBounds bounds = ComputeVisualBounds(table, wrap, layout, editorScrollPx, sourceLineCount, showLineNumbers);
            if (bounds.NeedsHorizontalScroll && bounds.BoxRect.Contains(x, y))
            {
                float maxScroll = GetMaxScrollX(bounds.MaxContentColumns, bounds.ContentClipRect.Width, cellW);
                float hDelta = MathF.Abs(deltaX) > 0.01f ? deltaX * cellW * 4f : -deltaY * cellW * 4f;
                SetScrollX(table.Id, GetScrollX(table.Id) + hDelta, maxScroll);
                return true;
            }
        }

        return false;
    }

    /// <summary>Scrolls <paramref name="table"/> horizontally so <paramref name="column"/> is visible inside its content clip.</summary>
    public void EnsureColumnVisible(
        EditorTableRegion table,
        int column,
        EditorWrapMap wrap,
        WorkspaceLayout layout,
        float editorScrollPx,
        int sourceLineCount,
        bool showLineNumbers)
    {
        EditorTableVisualBounds bounds = ComputeVisualBounds(table, wrap, layout, editorScrollPx, sourceLineCount, showLineNumbers);
        if (!bounds.NeedsHorizontalScroll)
        {
            return;
        }

        int cellW = layout.CellWidthPx;
        float caretLeftX = column * cellW;
        float caretRightX = caretLeftX + Math.Max(2, cellW);
        float currentScroll = GetScrollX(table.Id);
        float visibleWidth = bounds.ContentClipRect.Width;
        float maxScroll = GetMaxScrollX(bounds.MaxContentColumns, bounds.ContentClipRect.Width, cellW);

        if (caretLeftX < currentScroll)
        {
            SetScrollX(table.Id, Math.Max(0f, caretLeftX - cellW), maxScroll);
        }
        else if (caretRightX > currentScroll + visibleWidth)
        {
            SetScrollX(table.Id, caretRightX - visibleWidth + cellW, maxScroll);
        }
    }

    private bool SetScrollX(EditorTableId tableId, float px, float maxScroll)
    {
        float clamped = Math.Clamp(px, 0f, maxScroll);
        float previous = GetScrollX(tableId);
        if (MathF.Abs(clamped - previous) <= 0.01f)
        {
            return false;
        }

        _scrollX[tableId] = clamped;
        return true;
    }
}
