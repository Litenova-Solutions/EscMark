using EscMark.Markdown.Abstractions.Tables;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;

namespace EscMark.Workbench.Abstractions.Views.Document;

/// <summary>
/// Read-only view of the raw Markdown editor pane including text buffer, caret, selections, wrapped rows, tables, and scroll state.
/// </summary>
public interface IEditorPaneView
{
    /// <summary>Read-only text buffer for the active document, or <see langword="null"/> when no file is open.</summary>
    IReadOnlyTextBuffer? Buffer { get; }

    /// <summary>Current logical caret position in the editor buffer.</summary>
    TextPosition Cursor { get; }

    /// <summary>Active editor selection, or <see langword="null"/> when no text is selected.</summary>
    TextSelection? Selection { get; }

    /// <summary>Editor source selection synchronized from an active Preview selection, if any.</summary>
    TextSelection? SyncedSelectionFromPreview { get; }

    /// <summary>Current editor selection mode.</summary>
    SelectionMode SelectionMode { get; }

    /// <summary>Soft-wrapped visual editor rows matching the current viewport width.</summary>
    IReadOnlyList<WrappedEditorRow> WrapRows { get; }

    /// <summary>Detected Markdown pipe table regions within the editor buffer.</summary>
    IReadOnlyList<EditorTableRegion> Tables { get; }

    /// <summary>Current vertical scroll offset in physical pixels.</summary>
    int ScrollOffsetPx { get; }

    /// <summary>Current horizontal scroll offset in character columns.</summary>
    int HorizontalScrollCols { get; }

    /// <summary>Whether the user is currently dragging the editor vertical scrollbar thumb.</summary>
    bool IsScrollbarDragging { get; }

    /// <summary>Identifier of the Markdown table currently under the pointer, if any.</summary>
    EditorTableId? HoveredTableId { get; }

    /// <summary>Whether the inline table format button is currently hovered.</summary>
    bool IsTableFormatButtonHovered { get; }

    /// <summary>Identifier of the scrollable editor table whose horizontal scrollbar is currently being dragged, if any.</summary>
    EditorTableId? DraggingTableScrollbarId { get; }

    /// <summary>Maps a logical buffer position to its wrapped visual row and column indices.</summary>
    /// <param name="position">Logical position in <see cref="Buffer"/>.</param>
    (int Row, int Column) ToVisualPosition(TextPosition position);

    /// <summary>Returns the selected character column range on <paramref name="visualRowIndex"/>, or <see langword="null"/>.</summary>
    /// <param name="visualRowIndex">Zero-based visual row index into <see cref="WrapRows"/>.</param>
    ColumnRange? GetSelectionColumnsForRow(int visualRowIndex);

    /// <summary>Computes vertical scrollbar track and thumb geometry for the editor pane.</summary>
    ScrollbarGeometry? ComputeScrollbarGeometry();

    /// <summary>Returns whether temporary "Aligned" feedback is active for <paramref name="tableId"/>.</summary>
    /// <param name="tableId">Markdown table identifier.</param>
    bool IsTableFormattedFeedbackActive(EditorTableId tableId);

    /// <summary>Computes the physical-pixel bounding rectangle of the inline Format button for <paramref name="table"/>.</summary>
    /// <param name="table">Detected table region.</param>
    PaneRect? ComputeTableFormatButtonRect(EditorTableRegion table);

    /// <summary>Returns the current horizontal scroll offset in physical pixels for a scrollable editor table.</summary>
    /// <param name="tableId">Markdown table identifier.</param>
    int GetTableHorizontalScrollPx(EditorTableId tableId);

    /// <summary>Computes frame, content clip, and horizontal scrollbar bounds for a scrollable editor table, or <see langword="null"/> when disabled or hidden.</summary>
    /// <param name="table">Detected table region.</param>
    EditorTableVisualBounds? ComputeTableBounds(EditorTableRegion table);
}
