using EscMark.Markdown.Abstractions.Layout;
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
}
