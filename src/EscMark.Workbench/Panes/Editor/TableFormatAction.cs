using EscMark.Markdown.Abstractions.Tables;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Documents.Wrapping;
using EscMark.Workbench.Layout;

namespace EscMark.Workbench.Panes.Editor;

/// <summary>
/// Manages hover hit-testing, Format button geometry, and confirmation timing for Markdown pipe tables in the editor pane.
/// </summary>
internal sealed class TableFormatAction
{
    private static readonly TimeSpan FormatFeedbackDuration = TimeSpan.FromMilliseconds(WorkbenchMetrics.CopyFeedbackDurationMs);

    private readonly TimeProvider _timeProvider;
    private long _formattedTimestamp;

    /// <summary>Creates a new table format action state object.</summary>
    public TableFormatAction(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>Identifier of the Markdown table displaying temporary "Aligned" feedback, if any.</summary>
    public EditorTableId? FormattedTableId { get; private set; }

    /// <summary>Identifier of the Markdown table currently under the pointer, if any.</summary>
    public EditorTableId? HoveredTableId { get; set; }

    /// <summary>Whether the inline table format button is currently hovered.</summary>
    public bool IsFormatButtonHovered { get; set; }

    /// <summary>Whether format confirmation timing is currently active.</summary>
    public bool HasPendingTimer => FormattedTableId is not null;

    /// <summary>Clears expired format confirmation feedback.</summary>
    public bool Tick()
    {
        if (FormattedTableId is not null && _timeProvider.GetElapsedTime(_formattedTimestamp) >= FormatFeedbackDuration)
        {
            FormattedTableId = null;
            return true;
        }

        return false;
    }

    /// <summary>Records temporary "Aligned" feedback for <paramref name="tableId"/>.</summary>
    public void MarkFormatted(EditorTableId tableId)
    {
        FormattedTableId = tableId;
        _formattedTimestamp = _timeProvider.GetTimestamp();
    }

    /// <summary>Resets hover and feedback state.</summary>
    public void Reset()
    {
        FormattedTableId = null;
        HoveredTableId = null;
        IsFormatButtonHovered = false;
        _formattedTimestamp = 0;
    }

    /// <summary>Computes the physical-pixel bounding rectangle of the inline Format button for <paramref name="table"/>.</summary>
    public PaneRect ComputeFormatButtonRect(
        EditorTableRegion table,
        EditorWrapMap wrap,
        WorkspaceLayout geometry,
        float editorScrollPx,
        int sourceLineCount,
        bool showLineNumbers)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(wrap);
        ArgumentNullException.ThrowIfNull(geometry);

        int cellW = geometry.CellWidthPx;
        int cellH = geometry.CellHeightPx;
        int iconSize = WorkbenchMetrics.ComputeIconSizePx(cellH);
        int btnH = Math.Clamp(cellH + 4, 22, 30);
        int btnW = iconSize + (7 * cellW) + 22;

        int rightEdge = geometry.EditorRect.Right - geometry.ScrollbarTrackWidthPx - geometry.ScrollbarRightInsetPx - 8;
        int minLeft = geometry.EditorRect.X + geometry.GetTextStartOffsetPx(sourceLineCount, showLineNumbers) + 8;
        int btnX = Math.Max(minLeft, rightEdge - btnW);
        int headerVisRow = wrap.GetTableVisualRowRange(table).FirstVisualRow;
        int rowY = geometry.EditorRect.Y + geometry.DocumentHeaderHeightPx + geometry.PanePaddingY + (headerVisRow * cellH) - (int)editorScrollPx;
        int btnY = rowY + ((cellH - btnH) / 2);

        return new PaneRect(btnX, btnY, btnW, btnH);
    }

    /// <summary>Hit-tests Markdown pipe tables in the editor pane.</summary>
    public EditorTableId? HitTestTable(
        IReadOnlyList<EditorTableRegion> tables,
        EditorWrapMap wrap,
        WorkspaceLayout geometry,
        float editorScrollPx,
        int x,
        int y)
    {
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(wrap);
        ArgumentNullException.ThrowIfNull(geometry);

        if (!geometry.EditorRect.Contains(x, y))
        {
            return null;
        }

        int visRow = (int)MathF.Floor(
            (y - geometry.EditorRect.Y - geometry.DocumentHeaderHeightPx - geometry.PanePaddingY + editorScrollPx)
            / Math.Max(1, geometry.CellHeightPx));

        for (int i = 0; i < tables.Count; i++)
        {
            if (tables[i].IsCodeFence)
            {
                continue;
            }

            var range = wrap.GetTableVisualRowRange(tables[i]);
            if (visRow >= range.FirstVisualRow && visRow <= range.LastBlockVisualRow)
            {
                return tables[i].Id;
            }
        }

        return null;
    }

    /// <summary>Hit-tests inline Format buttons for Markdown pipe tables.</summary>
    public EditorTableId? HitTestFormatButton(
        IReadOnlyList<EditorTableRegion> tables,
        EditorWrapMap wrap,
        WorkspaceLayout geometry,
        float editorScrollPx,
        int sourceLineCount,
        bool showLineNumbers,
        int x,
        int y)
    {
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(wrap);
        ArgumentNullException.ThrowIfNull(geometry);

        for (int i = 0; i < tables.Count; i++)
        {
            EditorTableRegion table = tables[i];
            if (table.IsCodeFence || (!table.NeedsFormatting && FormattedTableId != table.Id))
            {
                continue;
            }

            if (ComputeFormatButtonRect(table, wrap, geometry, editorScrollPx, sourceLineCount, showLineNumbers).Contains(x, y))
            {
                return table.Id;
            }
        }

        return null;
    }
}
