using System.Text;
using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;
using EscMark.Workbench.Documents;
using EscMark.Workbench.Layout;

namespace EscMark.Workbench.Panes;

/// <summary>
/// Manages text selection, hit-testing, border-free extraction, and source-range synchronization for the rendered preview pane.
/// </summary>
internal sealed class PreviewSelection
{
    private readonly CodeBlockViewport _codeBlockViewport;
    private readonly WordBoundaryScanner _wordScanner;

    /// <summary>Creates a new preview selection helper.</summary>
    public PreviewSelection(CodeBlockViewport codeBlockViewport, WordBoundaryScanner? wordScanner = null)
    {
        ArgumentNullException.ThrowIfNull(codeBlockViewport);
        _codeBlockViewport = codeBlockViewport;
        _wordScanner = wordScanner ?? new WordBoundaryScanner();
    }

    /// <summary>Active preview text selection, if any.</summary>
    public TextSelection? Selection { get; set; }

    /// <summary>Source range highlighted in Preview synchronized from the active editor selection, if any.</summary>
    public SourceRange? SyncedSourceRange { get; set; }

    /// <summary>Whether the preview pane currently holds a non-empty text selection.</summary>
    public bool HasSelection => Selection is { IsEmpty: false };

    /// <summary>Clears any active preview selection.</summary>
    public void Clear() => Selection = null;

    /// <summary>Selects all rendered preview lines.</summary>
    public void SelectAll(DocumentLayout wrapped)
    {
        ArgumentNullException.ThrowIfNull(wrapped);
        if (wrapped.Lines.Count == 0)
        {
            Selection = null;
            return;
        }

        int lastLine = wrapped.Lines.Count - 1;
        Selection = new TextSelection(TextPosition.Zero, new TextPosition(lastLine, wrapped.Lines[lastLine].PlainTextLength));
    }

    /// <summary>Returns the selected character column range on <paramref name="visualLineIndex"/>, or <see langword="null"/>.</summary>
    public ColumnRange? GetSelectionColumnsForLine(int visualLineIndex, DocumentLayout wrapped)
    {
        ArgumentNullException.ThrowIfNull(wrapped);
        if (Selection is not { IsEmpty: false } sel)
        {
            return null;
        }

        if (visualLineIndex < sel.Start.Line || visualLineIndex > sel.End.Line)
        {
            return null;
        }

        if (visualLineIndex < 0 || visualLineIndex >= wrapped.Lines.Count)
        {
            return null;
        }

        StyledLine line = wrapped.Lines[visualLineIndex];
        if (line.IsCodeFrameLine)
        {
            return null;
        }

        int plainLen = line.PlainTextLength;
        int startCol = visualLineIndex == sel.Start.Line ? Math.Clamp(sel.Start.Column, 0, plainLen) : 0;
        int endCol = visualLineIndex == sel.End.Line
            ? Math.Clamp(sel.End.Column, startCol, plainLen)
            : Math.Max(plainLen, startCol + 1);
        return endCol > startCol ? new ColumnRange(startCol, endCol) : null;
    }

    /// <summary>Hit-tests a rendered preview line and column at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public TextPosition HitTest(
        int x,
        int y,
        DocumentLayout wrapped,
        WorkspaceLayout geometry,
        PreviewLineMetrics lineMetrics,
        float previewScrollPx,
        int previewWidthPercent,
        ViewMode viewMode,
        int sourceLineCount,
        bool showLineNumbers)
    {
        ArgumentNullException.ThrowIfNull(wrapped);
        if (wrapped.Lines.Count == 0)
        {
            return TextPosition.Zero;
        }

        (int contentX, _) = geometry.GetPreviewContentBounds(previewWidthPercent, viewMode);
        int textStartX = contentX + geometry.GetTextStartOffsetPx(sourceLineCount, showLineNumbers);
        int contentY = (int)MathF.Floor(y - geometry.PreviewRect.Y - geometry.DocumentHeaderHeightPx - geometry.PanePaddingY + previewScrollPx);
        int lineIdx = Math.Clamp(lineMetrics.FindLineAtY(contentY), 0, wrapped.Lines.Count - 1);
        StyledLine line = wrapped.Lines[lineIdx];

        if (line.CodeBlockId is { } blockId && wrapped.FindCodeBlock(blockId) is { } block)
        {
            if (line.IsCodeFrameLine)
            {
                lineIdx = lineIdx == block.Frame.HeaderLineIndex
                    ? Math.Min(block.Frame.EndLineIndex, lineIdx + 1)
                    : Math.Max(block.Frame.HeaderLineIndex, lineIdx - 1);
                line = wrapped.Lines[lineIdx];
            }

            CodeBlockVisualBounds bounds = _codeBlockViewport.ComputeVisualBounds(
                block, geometry, lineMetrics, previewScrollPx, previewWidthPercent, viewMode, sourceLineCount, showLineNumbers);
            float scrollX = _codeBlockViewport.GetScrollX(block.Id);
            int codeCol = (int)MathF.Round((x - bounds.ContentClipRect.X + scrollX) / Math.Max(1f, geometry.CellWidthPx));
            return new TextPosition(lineIdx, Math.Clamp(codeCol, 0, line.PlainTextLength));
        }

        int cellW = Math.Max(1, lineMetrics.GetLineCellWidth(lineIdx));
        int col = (int)MathF.Round((x - textStartX) / (float)cellW);
        return new TextPosition(lineIdx, Math.Clamp(col, 0, line.PlainTextLength));
    }

    /// <summary>Selects the word surrounding <paramref name="pos"/> in <paramref name="wrapped"/>.</summary>
    public void SelectWordAt(TextPosition pos, DocumentLayout wrapped)
    {
        ArgumentNullException.ThrowIfNull(wrapped);
        if (wrapped.Lines.Count == 0)
        {
            return;
        }

        int lineIdx = Math.Clamp(pos.Line, 0, wrapped.Lines.Count - 1);
        (int start, int end) = _wordScanner.FindWordBounds(wrapped.Lines[lineIdx].ExtractPlainText(), pos.Column);
        Selection = new TextSelection(new TextPosition(lineIdx, start), new TextPosition(lineIdx, end));
    }

    /// <summary>Selects an entire visual line inside <paramref name="wrapped"/>.</summary>
    public void SelectLineAt(int lineIdx, DocumentLayout wrapped)
    {
        ArgumentNullException.ThrowIfNull(wrapped);
        if (wrapped.Lines.Count == 0)
        {
            return;
        }

        int clampedLine = Math.Clamp(lineIdx, 0, wrapped.Lines.Count - 1);
        Selection = new TextSelection(new TextPosition(clampedLine, 0), new TextPosition(clampedLine, wrapped.Lines[clampedLine].PlainTextLength));
    }

    /// <summary>Extracts selected plain text excluding synthetic borders and code frame lines.</summary>
    public string ExtractSelectedText(DocumentLayout wrapped)
    {
        ArgumentNullException.ThrowIfNull(wrapped);
        if (Selection is not { IsEmpty: false } selection || wrapped.Lines.Count == 0)
        {
            return string.Empty;
        }

        int startLine = Math.Clamp(selection.Start.Line, 0, wrapped.Lines.Count - 1);
        int endLine = Math.Clamp(selection.End.Line, 0, wrapped.Lines.Count - 1);
        if (startLine == endLine)
        {
            StyledLine single = wrapped.Lines[startLine];
            return single.IsCodeFrameLine
                ? string.Empty
                : ExtractSelectableLineSlice(single, selection.Start.Column, selection.End.Column);
        }

        var sb = new StringBuilder();
        bool wroteAny = false;
        for (int line = startLine; line <= endLine; line++)
        {
            StyledLine styled = wrapped.Lines[line];
            if (styled.IsCodeFrameLine)
            {
                continue;
            }

            if (wroteAny)
            {
                sb.Append('\n');
            }

            int colStart = line == startLine ? selection.Start.Column : 0;
            int colEnd = line == endLine ? selection.End.Column : styled.PlainTextLength;
            sb.Append(ExtractSelectableLineSlice(styled, colStart, colEnd));
            wroteAny = true;
        }

        return sb.ToString();
    }

    /// <summary>Computes the source character range in <paramref name="editorBuffer"/> corresponding to its active selection.</summary>
    public SourceRange? ComputeSyncedEditorSourceRange(TextBuffer? editorBuffer, bool needsRecompile, DocumentLayout wrapped)
    {
        ArgumentNullException.ThrowIfNull(wrapped);
        if (editorBuffer is not { Selection: { IsEmpty: false, IsBox: false } sel } || needsRecompile || wrapped.Lines.Count == 0)
        {
            return null;
        }

        int start = editorBuffer.GetCharacterOffset(sel.Start);
        int end = editorBuffer.GetCharacterOffset(sel.End);
        return end > start ? new SourceRange(start, end - start) : null;
    }

    /// <summary>Maps the active preview selection back to an editor <see cref="TextSelection"/>.</summary>
    public TextSelection? ComputeSyncedEditorSelection(IReadOnlyTextBuffer? editorBuffer, bool needsRecompile, DocumentLayout wrapped)
    {
        ArgumentNullException.ThrowIfNull(wrapped);
        if (Selection is not { IsEmpty: false } pSel || editorBuffer is null || needsRecompile || wrapped.Lines.Count == 0)
        {
            return null;
        }

        (int minOffset, int maxOffset) = FindMappedSourceRange(pSel, wrapped);
        if (maxOffset <= minOffset || minOffset == int.MaxValue)
        {
            return null;
        }

        TextPosition edStart = editorBuffer.GetPositionFromOffset(minOffset);
        TextPosition edEnd = editorBuffer.GetPositionFromOffset(maxOffset);
        return edEnd > edStart ? new TextSelection(edStart, edEnd) : null;
    }

    private static (int MinOffset, int MaxOffset) FindMappedSourceRange(TextSelection selection, DocumentLayout wrapped)
    {
        int startLine = Math.Clamp(selection.Start.Line, 0, wrapped.Lines.Count - 1);
        int endLine = Math.Clamp(selection.End.Line, 0, wrapped.Lines.Count - 1);
        int minOffset = int.MaxValue;
        int maxOffset = -1;

        for (int lineIdx = startLine; lineIdx <= endLine; lineIdx++)
        {
            StyledLine line = wrapped.Lines[lineIdx];
            int plainLen = line.PlainTextLength;
            int colStart = lineIdx == startLine ? Math.Clamp(selection.Start.Column, 0, plainLen) : 0;
            int colEnd = lineIdx == endLine ? Math.Clamp(selection.End.Column, 0, plainLen) : plainLen;
            if (colEnd > colStart)
            {
                ExpandRangeFromLine(line, colStart, colEnd, ref minOffset, ref maxOffset);
            }
        }

        return (minOffset, maxOffset);
    }

    private static void ExpandRangeFromLine(StyledLine line, int colStart, int colEnd, ref int minOffset, ref int maxOffset)
    {
        ReadOnlySpan<StyledSpan> spans = line.Spans.Span;
        int spanCol = 0;
        for (int s = 0; s < spans.Length; s++)
        {
            StyledSpan span = spans[s];
            int spanLen = span.Length;
            int spanEnd = spanCol + spanLen;
            if (span.Source is { Length: > 0 } source && spanEnd > colStart && spanCol < colEnd)
            {
                int ovLocalStart = Math.Max(0, colStart - spanCol);
                int ovLocalEnd = Math.Min(spanLen, colEnd - spanCol);
                if (ovLocalEnd > ovLocalStart)
                {
                    int mappedStart = MapLocalOffset(source, spanLen, ovLocalStart);
                    int mappedEnd = source.Length == spanLen
                        ? source.Start + ovLocalEnd
                        : Math.Max(mappedStart + 1, MapLocalOffset(source, spanLen, ovLocalEnd));
                    minOffset = Math.Min(minOffset, mappedStart);
                    maxOffset = Math.Max(maxOffset, mappedEnd);
                }
            }

            spanCol = spanEnd;
        }
    }

    private static int MapLocalOffset(SourceRange source, int spanLength, int localOffset)
        => source.Length == spanLength
            ? source.Start + localOffset
            : source.Start + ((localOffset * source.Length) / Math.Max(1, spanLength));

    private static string ExtractSelectableLineSlice(StyledLine line, int colStart, int colEnd)
    {
        ReadOnlySpan<StyledSpan> spans = line.Spans.Span;
        int len = line.PlainTextLength;
        int start = Math.Clamp(colStart, 0, len);
        int end = Math.Clamp(colEnd, start, len);
        if (end <= start || spans.Length == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder(end - start);
        int cursor = 0;
        for (int i = 0; i < spans.Length; i++)
        {
            StyledSpan span = spans[i];
            int spanLen = span.Length;
            int spanEnd = cursor + spanLen;
            bool isSyntheticBorder = span.Source is null && span.Style.Foreground == ColorSlot.Border;
            if (!isSyntheticBorder && spanEnd > start && cursor < end)
            {
                int localS = Math.Max(0, start - cursor);
                int localE = Math.Min(spanLen, end - cursor);
                if (localE > localS)
                {
                    sb.Append(span.TextSpan.Slice(localS, localE - localS));
                }
            }

            cursor = spanEnd;
        }

        return sb.ToString();
    }
}
