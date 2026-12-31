using EscMark.Markdown.Abstractions.Tables;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;
using EscMark.Workbench.Documents;
using EscMark.Workbench.Layout;
using EscMark.Workbench.Settings;

namespace EscMark.Workbench.Panes.Editor;

/// <summary>
/// Domain aggregate root for the raw Markdown editor pane, owning scroll offsets, scrollbar dragging,
/// selection mode, synced preview selection, and inline table format actions.
/// </summary>
internal sealed class EditorPane : IEditorPaneView
{
    private readonly OpenDocument _document;
    private readonly WorkspaceLayout _layout;
    private readonly WorkbenchAppearance _appearance;
    private readonly TableFormatAction _tableFormat;
    private readonly EditorTableViewport _tableViewport;
    private float _scrollPx;
    private int _dragOffsetY;

    /// <summary>Initializes the editor pane aggregate.</summary>
    public EditorPane(
        OpenDocument document,
        WorkspaceLayout layout,
        WorkbenchAppearance appearance,
        TableFormatAction tableFormat,
        EditorTableViewport tableViewport)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(appearance);
        ArgumentNullException.ThrowIfNull(tableFormat);
        ArgumentNullException.ThrowIfNull(tableViewport);
        _document = document;
        _layout = layout;
        _appearance = appearance;
        _tableFormat = tableFormat;
        _tableViewport = tableViewport;
    }

    /// <summary>Inline table format hover and feedback state.</summary>
    public TableFormatAction TableFormat => _tableFormat;

    /// <summary>Horizontal scroll viewport state for wide Markdown table blocks.</summary>
    public EditorTableViewport TableViewport => _tableViewport;

    /// <inheritdoc />
    public IReadOnlyTextBuffer? Buffer => _document.Buffer;

    /// <inheritdoc />
    public TextPosition Cursor => _document.Buffer?.Cursor ?? TextPosition.Zero;

    /// <inheritdoc />
    public TextSelection? Selection => _document.Buffer?.Selection;

    /// <inheritdoc />
    public TextSelection? SyncedSelectionFromPreview { get; set; }

    /// <inheritdoc />
    public SelectionMode SelectionMode { get; set; } = SelectionMode.None;

    /// <inheritdoc />
    public IReadOnlyList<WrappedEditorRow> WrapRows => _document.EditorWrap.Rows;

    /// <inheritdoc />
    public IReadOnlyList<EditorTableRegion> Tables => _document.EditorWrap.Tables;

    /// <inheritdoc />
    public int ScrollOffsetPx => (int)MathF.Round(_scrollPx);

    /// <summary>High-precision vertical scroll offset in physical pixels.</summary>
    public float ScrollPx
    {
        get => _scrollPx;
        set => _scrollPx = value;
    }

    /// <inheritdoc />
    public int HorizontalScrollCols { get; set; }

    /// <inheritdoc />
    public bool IsScrollbarDragging { get; private set; }

    /// <inheritdoc />
    public EditorTableId? HoveredTableId => _tableFormat.HoveredTableId;

    /// <inheritdoc />
    public bool IsTableFormatButtonHovered => _tableFormat.IsFormatButtonHovered;

    /// <inheritdoc />
    public EditorTableId? DraggingTableScrollbarId => _tableViewport.DraggingScrollbarId;

    /// <summary>Whether the inline table format confirmation timer is active.</summary>
    public bool HasPendingTimer => _tableFormat.HasPendingTimer;

    /// <summary>Advances the table format feedback timer.</summary>
    public bool Tick() => _tableFormat.Tick();

    /// <summary>Updates the soft-wrap map to match the current viewport column width and word-wrap setting.</summary>
    public void EnsureWrapUpdated()
    {
        if (_document.Buffer is not { } buffer)
        {
            return;
        }

        int columns = _layout.GetEditorColumns(buffer.LineCount, _appearance.ShowLineNumbers);
        _document.EditorWrap.EnsureUpdated(
            buffer,
            _document.MarkdownDocument,
            columns,
            _appearance.EditorWordWrap,
            _appearance.ScrollEditorTables,
            buffer.LastEditStartLine,
            buffer.LastEditOldLineCount,
            buffer.LastEditNewLineCount,
            buffer.LastEditMayAffectTables);
    }

    /// <summary>Computes the maximum vertical scroll offset in physical pixels.</summary>
    public float GetMaxScrollPx()
    {
        int editorRows = Math.Max(1, _document.EditorWrap.Rows.Count);
        int bodyH = Math.Max(1, _layout.EditorRect.Height - _layout.DocumentHeaderHeightPx);
        return Math.Max(0f, (editorRows * _layout.CellHeightPx) + (_layout.PanePaddingY * 2) - bodyH);
    }

    /// <summary>Clamps vertical scroll offset to valid bounds.</summary>
    public void ClampScroll()
        => _scrollPx = Math.Clamp(_scrollPx, 0f, GetMaxScrollPx());

    /// <summary>Scrolls the editor vertically by <paramref name="deltaPx"/> physical pixels.</summary>
    public void ScrollBy(float deltaPx)
        => _scrollPx = Math.Clamp(_scrollPx + deltaPx, 0f, GetMaxScrollPx());

    /// <summary>Resets scroll offsets and table hover/feedback state.</summary>
    public void ResetScroll()
    {
        _scrollPx = 0f;
        HorizontalScrollCols = 0;
        _tableFormat.Reset();
        _tableViewport.Reset();
    }

    /// <summary>Ensures the active editor caret is scrolled into view vertically.</summary>
    public void EnsureCursorVisible()
    {
        if (!_layout.EditorRect.IsVisible || _document.Buffer is not { } buffer)
        {
            return;
        }

        (int visRow, _) = _document.EditorWrap.ToVisual(buffer.Cursor);
        float cursorY = visRow * _layout.CellHeightPx;
        int headerH = _layout.DocumentHeaderHeightPx;
        float visibleHeight = Math.Max(_layout.CellHeightPx, _layout.EditorRect.Height - headerH - (_layout.PanePaddingY * 2));

        if (cursorY < _scrollPx)
        {
            _scrollPx = cursorY;
        }
        else if (cursorY + _layout.CellHeightPx > _scrollPx + visibleHeight)
        {
            _scrollPx = cursorY + _layout.CellHeightPx - visibleHeight;
        }

        ClampScroll();

        bool cursorInScrollableTable = false;
        if (_appearance.ScrollEditorTables)
        {
            IReadOnlyList<EditorTableRegion> tables = Tables;
            for (int i = 0; i < tables.Count; i++)
            {
                if (tables[i].Lines.Contains(buffer.Cursor.Line))
                {
                    cursorInScrollableTable = true;
                    _tableViewport.EnsureColumnVisible(
                        tables[i],
                        buffer.Cursor.Column,
                        _document.EditorWrap,
                        _layout,
                        _scrollPx,
                        buffer.LineCount,
                        _appearance.ShowLineNumbers);
                    break;
                }
            }
        }

        if (!cursorInScrollableTable && !_appearance.EditorWordWrap)
        {
            int visibleCols = Math.Max(8, _layout.GetEditorColumns(buffer.LineCount, _appearance.ShowLineNumbers));
            int col = buffer.Cursor.Column;
            if (col < HorizontalScrollCols)
            {
                HorizontalScrollCols = Math.Max(0, col - 2);
            }
            else if (col >= HorizontalScrollCols + visibleCols)
            {
                HorizontalScrollCols = Math.Max(0, col - visibleCols + 3);
            }
        }
        else if (_appearance.EditorWordWrap)
        {
            HorizontalScrollCols = 0;
        }
    }

    /// <summary>Begins dragging the editor vertical scrollbar thumb.</summary>
    public bool StartScrollbarDrag(ScrollbarGeometry geometry, int y)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        if (!geometry.IsVisible)
        {
            return false;
        }

        IsScrollbarDragging = true;
        _dragOffsetY = ScrollbarMath.ComputeVerticalDragOffsetY(geometry, y);
        return true;
    }

    /// <summary>Updates the editor vertical scroll offset while dragging the scrollbar thumb.</summary>
    public bool UpdateScrollbarDrag(int y)
    {
        if (!IsScrollbarDragging)
        {
            return false;
        }

        ScrollbarGeometry? geometry = ComputeScrollbarGeometry();
        if (geometry is null || !geometry.IsVisible)
        {
            return false;
        }

        _scrollPx = ScrollbarMath.ComputeVerticalScrollFromDragY(geometry, _dragOffsetY, y, GetMaxScrollPx());
        return true;
    }

    /// <summary>Ends any active scrollbar thumb drag.</summary>
    public void EndScrollbarDrag() => IsScrollbarDragging = false;

    /// <summary>Updates hovered table and format button state at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public void UpdateTableHover(int x, int y)
    {
        int sourceLines = _document.Buffer?.LineCount ?? 1;
        EditorTableId? buttonId = _tableFormat.HitTestFormatButton(Tables, _document.EditorWrap, _layout, _scrollPx, sourceLines, _appearance.ShowLineNumbers, x, y);
        _tableFormat.IsFormatButtonHovered = buttonId is not null;
        _tableFormat.HoveredTableId = buttonId ?? _tableFormat.HitTestTable(Tables, _document.EditorWrap, _layout, _scrollPx, x, y);
    }

    /// <summary>Clears hovered table and format button state.</summary>
    public void ClearTableHover()
    {
        _tableFormat.HoveredTableId = null;
        _tableFormat.IsFormatButtonHovered = false;
    }

    /// <summary>Marks <paramref name="tableId"/> as formatted for confirmation display.</summary>
    public void MarkTableFormatted(EditorTableId tableId) => _tableFormat.MarkFormatted(tableId);

    /// <inheritdoc />
    public (int Row, int Column) ToVisualPosition(TextPosition position)
        => _document.EditorWrap.ToVisual(position);

    /// <inheritdoc />
    public ColumnRange? GetSelectionColumnsForRow(int visualRowIndex)
    {
        TextSelection? active = Selection ?? SyncedSelectionFromPreview;
        if (active is not { IsEmpty: false } sel)
        {
            return null;
        }

        IReadOnlyList<WrappedEditorRow> rows = _document.EditorWrap.Rows;
        if (visualRowIndex < 0 || visualRowIndex >= rows.Count)
        {
            return null;
        }

        WrappedEditorRow row = rows[visualRowIndex];
        if (sel.IsBox)
        {
            if (row.LogicalLine < sel.MinLine || row.LogicalLine > sel.MaxLine)
            {
                return null;
            }

            int boxStart = Math.Max(0, sel.MinColumn - row.StartColumn);
            int boxEnd = Math.Min(row.Length, sel.MaxColumn - row.StartColumn);
            return boxEnd > boxStart ? new ColumnRange(boxStart, boxEnd) : null;
        }

        if (row.LogicalLine < sel.Start.Line || row.LogicalLine > sel.End.Line)
        {
            return null;
        }

        int lineStart = row.LogicalLine == sel.Start.Line ? sel.Start.Column : 0;
        int lineEnd = row.LogicalLine == sel.End.Line ? sel.End.Column : int.MaxValue;
        int visStart = Math.Max(0, lineStart - row.StartColumn);
        int visEnd = Math.Min(row.Length, lineEnd - row.StartColumn);
        return visEnd > visStart ? new ColumnRange(visStart, visEnd) : null;
    }

    /// <inheritdoc />
    public ScrollbarGeometry? ComputeScrollbarGeometry()
    {
        if (!_layout.EditorRect.IsVisible || _document.ActiveFile is null)
        {
            return null;
        }

        PaneRect bodyRect = ScrollbarMath.CreateDocumentBodyRect(_layout.EditorRect, _layout.DocumentHeaderHeightPx);
        if (bodyRect.Height < 32)
        {
            return null;
        }

        float contentHeight = (Math.Max(1, _document.EditorWrap.Rows.Count) * _layout.CellHeightPx) + (_layout.PanePaddingY * 2);
        ScrollbarGeometry geometry = ScrollbarGeometry.ComputeVertical(
            bodyRect,
            _scrollPx,
            contentHeight,
            _layout.ScrollbarTrackWidthPx,
            _layout.ScrollbarRightInsetPx);
        return geometry.IsVisible ? geometry : null;
    }

    /// <inheritdoc />
    public bool IsTableFormattedFeedbackActive(EditorTableId tableId)
        => _tableFormat.FormattedTableId == tableId;

    /// <inheritdoc />
    public PaneRect? ComputeTableFormatButtonRect(EditorTableRegion table)
    {
        ArgumentNullException.ThrowIfNull(table);
        if (!_layout.EditorRect.IsVisible
            || _document.ActiveFile is null
            || table.IsCodeFence
            || (!table.NeedsFormatting && !IsTableFormattedFeedbackActive(table.Id)))
        {
            return null;
        }

        int sourceLines = _document.Buffer?.LineCount ?? 1;
        return _tableFormat.ComputeFormatButtonRect(table, _document.EditorWrap, _layout, _scrollPx, sourceLines, _appearance.ShowLineNumbers);
    }

    /// <inheritdoc />
    public int GetTableHorizontalScrollPx(EditorTableId tableId)
        => (int)MathF.Round(_tableViewport.GetScrollX(tableId));

    /// <inheritdoc />
    public EditorTableVisualBounds? ComputeTableBounds(EditorTableRegion table)
    {
        ArgumentNullException.ThrowIfNull(table);
        if (!_appearance.ScrollEditorTables || !_layout.EditorRect.IsVisible || _document.ActiveFile is null)
        {
            return null;
        }

        int sourceLines = _document.Buffer?.LineCount ?? 1;
        return _tableViewport.ComputeVisualBounds(table, _document.EditorWrap, _layout, _scrollPx, sourceLines, _appearance.ShowLineNumbers);
    }

    /// <summary>Hit-tests horizontal scrollbars for scrollable editor tables at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public EditorTableId? HitTestTableScrollbar(int x, int y)
    {
        if (!_appearance.ScrollEditorTables || !_layout.EditorRect.IsVisible || _document.ActiveFile is null)
        {
            return null;
        }

        int sourceLines = _document.Buffer?.LineCount ?? 1;
        return _tableViewport.HitTestScrollbar(Tables, _document.EditorWrap, _layout, _scrollPx, sourceLines, _appearance.ShowLineNumbers, x, y);
    }

    /// <summary>Attempts to begin dragging the horizontal scrollbar for <paramref name="table"/>.</summary>
    public bool TryStartTableScrollbarDrag(EditorTableRegion table, int x, int y)
    {
        ArgumentNullException.ThrowIfNull(table);
        if (!_appearance.ScrollEditorTables)
        {
            return false;
        }

        int sourceLines = _document.Buffer?.LineCount ?? 1;
        return _tableViewport.TryStartScrollbarDrag(table, _document.EditorWrap, _layout, _scrollPx, sourceLines, _appearance.ShowLineNumbers, x, y);
    }

    /// <summary>Updates horizontal scroll offset while dragging the editor table scrollbar thumb.</summary>
    public bool UpdateTableScrollbarDrag(EditorTableRegion table, int x)
    {
        ArgumentNullException.ThrowIfNull(table);
        int sourceLines = _document.Buffer?.LineCount ?? 1;
        return _tableViewport.UpdateScrollbarDrag(table, _document.EditorWrap, _layout, _scrollPx, sourceLines, _appearance.ShowLineNumbers, x);
    }

    /// <summary>Ends any active editor table horizontal scrollbar drag.</summary>
    public void EndTableScrollbarDrag() => _tableViewport.EndScrollbarDrag();

    /// <summary>Attempts to scroll a hovered wide editor table horizontally from wheel input.</summary>
    public bool TryScrollTableByWheel(int x, int y, float deltaY, float deltaX, KeyModifiers modifiers)
    {
        if (!_appearance.ScrollEditorTables || !_layout.EditorRect.IsVisible || _document.ActiveFile is null)
        {
            return false;
        }

        int sourceLines = _document.Buffer?.LineCount ?? 1;
        return _tableViewport.TryScrollByWheel(Tables, _document.EditorWrap, _layout, _scrollPx, sourceLines, _appearance.ShowLineNumbers, x, y, deltaY, deltaX, modifiers);
    }

    /// <summary>Finds an editor table region by its typed identifier.</summary>
    public EditorTableRegion? FindTable(EditorTableId tableId)
    {
        IReadOnlyList<EditorTableRegion> tables = Tables;
        for (int i = 0; i < tables.Count; i++)
        {
            if (tables[i].Id == tableId)
            {
                return tables[i];
            }
        }

        return null;
    }
}
