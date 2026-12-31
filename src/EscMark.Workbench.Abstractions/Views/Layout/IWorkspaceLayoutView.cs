namespace EscMark.Workbench.Abstractions.Views.Layout;

/// <summary>
/// Read-only view of viewport metrics, typography cell sizes, pane bounds, dividers, and titlebar drag regions.
/// </summary>
public interface IWorkspaceLayoutView
{
    /// <summary>Viewport width in physical pixels.</summary>
    int ViewportWidthPx { get; }

    /// <summary>Viewport height in physical pixels.</summary>
    int ViewportHeightPx { get; }

    /// <summary>Display DPI scale factor reported by the host surface.</summary>
    float DpiScale { get; }

    /// <summary>Base monospace character cell width in physical pixels.</summary>
    int CellWidthPx { get; }

    /// <summary>Base monospace character cell height in physical pixels.</summary>
    int CellHeightPx { get; }

    /// <summary>Line-number gutter digit cell width in physical pixels.</summary>
    int GutterCellWidthPx { get; }

    /// <summary>Top menu bar height in physical pixels.</summary>
    int TopBarHeightPx { get; }

    /// <summary>Bottom status bar height in physical pixels.</summary>
    int StatusBarHeightPx { get; }

    /// <summary>Pane header strip height in physical pixels.</summary>
    int PaneHeaderHeightPx { get; }

    /// <summary>Document header strip height inside editor and preview panes in physical pixels.</summary>
    int DocumentHeaderHeightPx { get; }

    /// <summary>Vertical content padding inside scrollable panes in physical pixels.</summary>
    int PanePaddingY { get; }

    /// <summary>Vertical scrollbar track width in physical pixels.</summary>
    int ScrollbarTrackWidthPx { get; }

    /// <summary>Inset from pane right edge to the vertical scrollbar track in physical pixels.</summary>
    int ScrollbarRightInsetPx { get; }

    /// <summary>Top offset from the file tree pane top edge to its first visible node row.</summary>
    int TreeContentTopOffsetPx { get; }

    /// <summary>Horizontal offset from the editor pane left edge to the start of editable text.</summary>
    int EditorTextStartOffsetPx { get; }

    /// <summary>Horizontal origin of centered Preview content in physical pixels.</summary>
    int PreviewContentOriginX { get; }

    /// <summary>Width of centered Preview content in physical pixels.</summary>
    int PreviewContentWidthPx { get; }

    /// <summary>Horizontal offset from <see cref="PreviewContentOriginX"/> to the start of rendered text.</summary>
    int PreviewTextStartOffsetPx { get; }

    /// <summary>Bounding rectangle of the top menu bar.</summary>
    PaneRect TopBarRect { get; }

    /// <summary>Bounding rectangle of the bottom status bar.</summary>
    PaneRect StatusBarRect { get; }

    /// <summary>Bounding rectangle of the workspace file tree sidebar.</summary>
    PaneRect FileTreeRect { get; }

    /// <summary>Bounding rectangle of the raw Markdown editor pane.</summary>
    PaneRect EditorRect { get; }

    /// <summary>Bounding rectangle of the rendered Markdown preview pane.</summary>
    PaneRect PreviewRect { get; }

    /// <summary>Bounding rectangle of the draggable divider between the file tree and document panes.</summary>
    PaneRect TreeSplitterRect { get; }

    /// <summary>Bounding rectangle of the draggable divider between editor and preview panes.</summary>
    PaneRect SplitDividerRect { get; }

    /// <summary>Computes the horizontal offset to the gutter divider line for <paramref name="sourceLineCount"/> lines.</summary>
    /// <param name="sourceLineCount">Number of logical source lines in the active document.</param>
    int GetGutterDividerOffsetPx(int sourceLineCount);

    /// <summary>Returns whether (<paramref name="x"/>, <paramref name="y"/>) lies on a draggable background region of the integrated top bar.</summary>
    /// <param name="x">Pointer X coordinate in physical pixels.</param>
    /// <param name="y">Pointer Y coordinate in physical pixels.</param>
    bool IsTopBarDraggablePoint(int x, int y);
}
