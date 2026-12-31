using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Layout.Regions;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Abstractions.Views.Preview;

/// <summary>
/// Read-only view of the rendered Markdown preview pane including line metrics, scroll state, selections, and fenced code blocks.
/// </summary>
public interface IPreviewPaneView
{
    /// <summary>Cached line height and vertical offset metrics for rendered Preview lines.</summary>
    IPreviewLineMetrics LineMetrics { get; }

    /// <summary>Current vertical scroll offset of the preview pane in physical pixels.</summary>
    int ScrollOffsetPx { get; }

    /// <summary>Whether the user is currently dragging the preview vertical scrollbar thumb.</summary>
    bool IsScrollbarDragging { get; }

    /// <summary>Whether the preview pane currently holds a non-empty text selection.</summary>
    bool HasSelection { get; }

    /// <summary>Source range highlighted in Preview synchronized from the active editor caret or selection, if any.</summary>
    SourceRange? SyncedSourceRange { get; }

    /// <summary>Identifier of the code block whose horizontal scrollbar is currently being dragged, if any.</summary>
    CodeBlockId? DraggingCodeBlockScrollbarId { get; }

    /// <summary>Computes vertical scrollbar track and thumb geometry for the preview pane.</summary>
    ScrollbarGeometry? ComputeScrollbarGeometry();

    /// <summary>Returns the selected character column range on <paramref name="visualLineIndex"/>, or <see langword="null"/>.</summary>
    /// <param name="visualLineIndex">Zero-based rendered line index.</param>
    ColumnRange? GetSelectionColumnsForLine(int visualLineIndex);

    /// <summary>Returns the current horizontal scroll offset in physical pixels for code block <paramref name="id"/>.</summary>
    /// <param name="id">Code block identifier.</param>
    int GetCodeBlockHorizontalScrollPx(CodeBlockId id);

    /// <summary>Returns the maximum horizontal scroll offset in physical pixels for code block <paramref name="id"/>.</summary>
    /// <param name="id">Code block identifier.</param>
    int GetCodeBlockMaxHorizontalScrollPx(CodeBlockId id);

    /// <summary>Returns whether temporary "Copied" feedback is active for code block <paramref name="id"/>.</summary>
    /// <param name="id">Code block identifier.</param>
    bool IsCodeBlockCopiedFeedbackActive(CodeBlockId id);

    /// <summary>Computes physical-pixel frame, clip, and horizontal scrollbar bounds for <paramref name="region"/>.</summary>
    /// <param name="region">Fenced code block layout region.</param>
    CodeBlockVisualBounds? ComputeCodeBlockBounds(CodeBlockRegion region);

    /// <summary>Computes the physical-pixel bounding rectangle of the copy button for <paramref name="region"/>.</summary>
    /// <param name="region">Fenced code block layout region.</param>
    PaneRect? ComputeCodeBlockCopyButtonRect(CodeBlockRegion region);

    /// <summary>Computes physical-pixel card and image bounds for <paramref name="image"/>.</summary>
    /// <param name="image">Standalone image layout region.</param>
    ImageVisualBounds? ComputeImageBounds(ImageRegion image);

    /// <summary>Computes the physical-pixel bounding rectangle of the floating link pill for a linked <paramref name="image"/>, or <see langword="null"/> when unlinked.</summary>
    /// <param name="image">Standalone image layout region.</param>
    PaneRect? ComputeImageLinkButtonRect(ImageRegion image);

    /// <summary>Computes physical-pixel wrapped row and item bounds for a horizontal <paramref name="strip"/>.</summary>
    /// <param name="strip">Horizontal image or badge strip layout region.</param>
    ImageStripVisualBounds? ComputeImageStripBounds(ImageStripRegion strip);

    /// <summary>Computes physical-pixel bounding rectangle and media state for an <paramref name="inlineImage"/> span.</summary>
    /// <param name="inlineImage">Inline image layout region.</param>
    InlineImageVisualBounds? ComputeInlineImageBounds(InlineImageRegion inlineImage);

    /// <summary>Computes physical-pixel card and diagram bounds for a <paramref name="diagram"/> block.</summary>
    /// <param name="diagram">Diagram or display math layout region.</param>
    DiagramVisualBounds? ComputeDiagramBounds(DiagramRegion diagram);

    /// <summary>Returns whether the collapsible details section <paramref name="id"/> is currently expanded.</summary>
    /// <param name="id">Details section identifier.</param>
    bool IsDetailsExpanded(DetailsSectionId id);

    /// <summary>Returns whether diagram <paramref name="id"/> is currently displaying its raw source text.</summary>
    /// <param name="id">Diagram region identifier.</param>
    bool IsDiagramShowingSource(DiagramId id);

    /// <summary>Returns whether <paramref name="visualLineIndex"/> is hidden inside a collapsed details section.</summary>
    /// <param name="visualLineIndex">Zero-based rendered line index.</param>
    bool IsLineHiddenByCollapsedDetails(int visualLineIndex);

    /// <summary>Reports the measured rendered pixel dimensions of diagram <paramref name="id"/> back to Preview layout.</summary>
    /// <param name="id">Diagram region identifier.</param>
    /// <param name="widthPx">Rendered diagram width in physical pixels.</param>
    /// <param name="heightPx">Rendered diagram height in physical pixels.</param>
    void ReportDiagramSize(DiagramId id, int widthPx, int heightPx);
}
