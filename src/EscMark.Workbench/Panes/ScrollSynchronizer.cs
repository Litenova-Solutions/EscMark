using EscMark.Markdown.Abstractions.Layout;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Documents;
using EscMark.Workbench.Documents.Wrapping;
using EscMark.Workbench.Layout;

namespace EscMark.Workbench.Panes;

/// <summary>
/// Synchronizes vertical scroll positions and reveals source lines between <see cref="EditorPane"/> and <see cref="PreviewPane"/>.
/// </summary>
internal sealed class ScrollSynchronizer
{
    private readonly EditorPane _editor;
    private readonly PreviewPane _preview;
    private readonly WorkspaceLayout _layout;
    private readonly OpenDocument _document;

    /// <summary>Creates a new scroll synchronizer.</summary>
    public ScrollSynchronizer(
        EditorPane editor,
        PreviewPane preview,
        WorkspaceLayout layout,
        OpenDocument document)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(preview);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(document);
        _editor = editor;
        _preview = preview;
        _layout = layout;
        _document = document;
    }

    /// <summary>Synchronizes the Preview vertical scroll offset to match the top source line in the Editor.</summary>
    public void SyncPreviewToEditor()
    {
        DocumentLayout wrapped = _document.Layout;
        EditorWrapMap editorWrap = _document.EditorWrap;
        if (!_layout.EditorRect.IsVisible || !_layout.PreviewRect.IsVisible || wrapped.Lines.Count == 0 || editorWrap.Rows.Count == 0)
        {
            return;
        }

        float maxEditor = _editor.GetMaxScrollPx();
        float maxPreview = _preview.GetMaxScrollPx();
        if (_editor.ScrollPx <= 1f)
        {
            _preview.ScrollPx = 0f;
            return;
        }

        if (maxEditor > 0f && _editor.ScrollPx >= maxEditor - 1f)
        {
            _preview.ScrollPx = maxPreview;
            return;
        }

        float srcLineF = ComputeEditorTopSourceLine(editorWrap);
        int sourceLineCount = Math.Max(1, _document.Buffer?.LineCount ?? 1);
        float targetPreviewRow = MapSourceLineToPreviewRow(srcLineF, wrapped, sourceLineCount);
        _preview.ScrollPx = Math.Clamp(InterpolatePreviewRowToPx(targetPreviewRow, wrapped), 0f, maxPreview);
    }

    /// <summary>Synchronizes the Editor vertical scroll offset to match the top visible line in Preview.</summary>
    public void SyncEditorToPreview()
    {
        DocumentLayout wrapped = _document.Layout;
        EditorWrapMap editorWrap = _document.EditorWrap;
        if (!_layout.EditorRect.IsVisible || !_layout.PreviewRect.IsVisible || wrapped.Lines.Count == 0 || editorWrap.Rows.Count == 0)
        {
            return;
        }

        float maxPreview = _preview.GetMaxScrollPx();
        float maxEditor = _editor.GetMaxScrollPx();
        if (_preview.ScrollPx <= 1f)
        {
            _editor.ScrollPx = 0f;
            return;
        }

        if (maxPreview > 0f && _preview.ScrollPx >= maxPreview - 1f)
        {
            _editor.ScrollPx = maxEditor;
            return;
        }

        int topLine = _preview.Metrics.FindLineAtY((int)MathF.Floor(_preview.ScrollPx));
        int lineTop = _preview.Metrics.GetLineTopY(topLine);
        int lineH = Math.Max(1, _preview.Metrics.GetLineHeight(topLine));
        float topPreviewRowF = topLine + Math.Clamp((_preview.ScrollPx - lineTop) / lineH, 0f, 1f);

        int sourceLineCount = Math.Max(1, _document.Buffer?.LineCount ?? 1);
        float srcLineF = MapPreviewRowToSourceLine(topPreviewRowF, wrapped, sourceLineCount);
        int logicalLine = Math.Clamp((int)MathF.Floor(srcLineF) - 1, 0, sourceLineCount - 1);
        float fracInLine = Math.Clamp(srcLineF - MathF.Floor(srcLineF), 0f, 1f);

        (int firstVisRow, _) = editorWrap.ToVisual(new TextPosition(logicalLine, 0));
        int lastVisRow = firstVisRow;
        while (lastVisRow + 1 < editorWrap.Rows.Count && editorWrap.Rows[lastVisRow + 1].LogicalLine == logicalLine)
        {
            lastVisRow++;
        }

        float targetEditorVisRow = firstVisRow + (fracInLine * Math.Max(1, lastVisRow - firstVisRow + 1));
        _editor.ScrollPx = Math.Clamp(targetEditorVisRow * Math.Max(1, _layout.CellHeightPx), 0f, maxEditor);
    }

    /// <summary>Scrolls the Preview pane so the specified 1-based source line is visible.</summary>
    public void RevealSourceLine(int sourceLineNumber)
    {
        DocumentLayout wrapped = _document.Layout;
        if (!_layout.PreviewRect.IsVisible || wrapped.Lines.Count == 0)
        {
            return;
        }

        int sourceLineCount = Math.Max(1, _document.Buffer?.LineCount ?? 1);
        float previewRow = MapSourceLineToPreviewRow(Math.Max(1, sourceLineNumber), wrapped, sourceLineCount);
        float previewY = InterpolatePreviewRowToPx(previewRow, wrapped);
        float maxPreview = _preview.GetMaxScrollPx();
        _preview.ScrollPx = Math.Clamp(previewY, 0f, maxPreview);
    }

    private float ComputeEditorTopSourceLine(EditorWrapMap editorWrap)
    {
        int cellH = Math.Max(1, _layout.CellHeightPx);
        float topVisRowF = _editor.ScrollPx / cellH;
        int topVisRow = Math.Clamp((int)MathF.Floor(topVisRowF), 0, Math.Max(0, editorWrap.Rows.Count - 1));
        float fracInRow = Math.Clamp(topVisRowF - topVisRow, 0f, 1f);
        int logicalLine = editorWrap.Rows[topVisRow].LogicalLine;

        int lineStartRow = topVisRow;
        while (lineStartRow > 0 && editorWrap.Rows[lineStartRow - 1].LogicalLine == logicalLine)
        {
            lineStartRow--;
        }

        int lineEndRow = topVisRow;
        while (lineEndRow + 1 < editorWrap.Rows.Count && editorWrap.Rows[lineEndRow + 1].LogicalLine == logicalLine)
        {
            lineEndRow++;
        }

        int spanRows = Math.Max(1, lineEndRow - lineStartRow + 1);
        return (logicalLine + 1) + (((topVisRow - lineStartRow) + fracInRow) / spanRows);
    }

    private float InterpolatePreviewRowToPx(float rowF, DocumentLayout wrapped)
    {
        if (wrapped.Lines.Count == 0 || rowF <= 0f)
        {
            return 0f;
        }

        if (rowF >= wrapped.Lines.Count)
        {
            return _preview.Metrics.TotalHeightPx;
        }

        int row = (int)MathF.Floor(rowF);
        float frac = rowF - row;
        return _preview.Metrics.GetLineTopY(row) + (frac * _preview.Metrics.GetLineHeight(row));
    }

    private static float MapSourceLineToPreviewRow(float sourceLine1Based, DocumentLayout wrapped, int sourceLineCount)
    {
        IReadOnlyList<StyledLine> lines = wrapped.Lines;
        if (lines.Count == 0)
        {
            return 0f;
        }

        float prevSrc = 1f;
        float prevRow = 0f;
        float nextSrc = Math.Max(2f, sourceLineCount + 1f);
        float nextRow = lines.Count;

        for (int i = 0; i < lines.Count; i++)
        {
            if (lines[i].SourceLineNumber is not { } src || src <= 0)
            {
                continue;
            }

            if (src <= sourceLine1Based)
            {
                prevSrc = src;
                prevRow = i;
            }
            else
            {
                nextSrc = src;
                nextRow = i;
                break;
            }
        }

        float t = nextSrc > prevSrc ? Math.Clamp((sourceLine1Based - prevSrc) / (nextSrc - prevSrc), 0f, 1f) : 0f;
        return prevRow + (t * (nextRow - prevRow));
    }

    private static float MapPreviewRowToSourceLine(float previewRow, DocumentLayout wrapped, int sourceLineCount)
    {
        IReadOnlyList<StyledLine> lines = wrapped.Lines;
        if (lines.Count == 0)
        {
            return 1f;
        }

        float prevRow = 0f;
        float prevSrc = 1f;
        float nextRow = lines.Count;
        float nextSrc = Math.Max(2f, sourceLineCount + 1f);

        for (int i = 0; i < lines.Count; i++)
        {
            if (lines[i].SourceLineNumber is not { } src || src <= 0)
            {
                continue;
            }

            if (i <= previewRow)
            {
                prevRow = i;
                prevSrc = src;
            }
            else
            {
                nextRow = i;
                nextSrc = src;
                break;
            }
        }

        float t = nextRow > prevRow ? Math.Clamp((previewRow - prevRow) / (nextRow - prevRow), 0f, 1f) : 0f;
        return prevSrc + (t * (nextSrc - prevSrc));
    }
}
