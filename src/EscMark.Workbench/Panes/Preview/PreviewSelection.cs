using System.Text;
using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;
using EscMark.Workbench.Documents;
using EscMark.Workbench.Layout;

namespace EscMark.Workbench.Panes.Preview;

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
        if (line.IsCodeFrameLine || !HasAnySelectableSpan(line))
        {
            return null;
        }

        if (TryGetSingleTableCellSelection(sel, wrapped, out int cellIndex))
        {
            return GetCellSelectionColumnsForLine(visualLineIndex, line, sel, cellIndex);
        }

        int plainLen = line.PlainTextLength;
        int startCol = visualLineIndex == sel.Start.Line ? Math.Clamp(sel.Start.Column, 0, plainLen) : 0;
        int endCol = visualLineIndex == sel.End.Line
            ? Math.Clamp(sel.End.Column, startCol, plainLen)
            : plainLen;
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
        StyledLine line = wrapped.Lines[lineIdx];
        (int start, int end) = _wordScanner.FindWordBounds(line.ExtractPlainText(), pos.Column);
        if (TryFindTableCellAtColumn(line, pos.Column, out TableCellBounds cell))
        {
            start = Math.Clamp(start, cell.ContentStartColumn, cell.ContentEndColumn);
            end = Math.Clamp(end, start, cell.ContentEndColumn);
        }

        Selection = new TextSelection(new TextPosition(lineIdx, start), new TextPosition(lineIdx, end));
    }

    /// <summary>Selects an entire visual line inside <paramref name="wrapped"/>, or the enclosing table cell when <paramref name="pos"/> falls inside a table.</summary>
    public void SelectLineAt(TextPosition pos, DocumentLayout wrapped)
    {
        ArgumentNullException.ThrowIfNull(wrapped);
        if (wrapped.Lines.Count == 0)
        {
            return;
        }

        int clampedLine = Math.Clamp(pos.Line, 0, wrapped.Lines.Count - 1);
        if (TryFindTableCellAtColumn(wrapped.Lines[clampedLine], pos.Column, out TableCellBounds cell))
        {
            int rowStart = clampedLine;
            while (rowStart > 0 && IsTableDataRow(wrapped.Lines[rowStart - 1]))
            {
                rowStart--;
            }

            int rowEnd = clampedLine;
            while (rowEnd + 1 < wrapped.Lines.Count && IsTableDataRow(wrapped.Lines[rowEnd + 1]))
            {
                rowEnd++;
            }

            int firstLine = -1;
            int firstCol = 0;
            int lastLine = -1;
            int lastCol = 0;
            for (int l = rowStart; l <= rowEnd; l++)
            {
                if (TryGetTableCellByIndex(wrapped.Lines[l], cell.CellIndex, out TableCellBounds subCell)
                    && subCell.ContentEndColumn > subCell.ContentStartColumn)
                {
                    if (firstLine < 0)
                    {
                        firstLine = l;
                        firstCol = subCell.ContentStartColumn;
                    }

                    lastLine = l;
                    lastCol = subCell.ContentEndColumn;
                }
            }

            if (firstLine >= 0)
            {
                Selection = new TextSelection(new TextPosition(firstLine, firstCol), new TextPosition(lastLine, lastCol));
                return;
            }
        }

        SelectLineAt(clampedLine, wrapped);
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
        bool singleCell = TryGetSingleTableCellSelection(selection, wrapped, out int cellIndex);

        if (startLine == endLine)
        {
            StyledLine single = wrapped.Lines[startLine];
            if (single.IsCodeFrameLine)
            {
                return string.Empty;
            }

            if (singleCell)
            {
                ColumnRange? cellCols = GetCellSelectionColumnsForLine(startLine, single, selection, cellIndex);
                return cellCols is { IsEmpty: false } c
                    ? ExtractSelectableLineSlice(single, c.StartColumn, c.EndColumn)
                    : string.Empty;
            }

            return ExtractSelectableLineSlice(single, selection.Start.Column, selection.End.Column);
        }

        var sb = new StringBuilder();
        bool wroteAny = false;
        for (int line = startLine; line <= endLine; line++)
        {
            StyledLine styled = wrapped.Lines[line];
            if (styled.IsCodeFrameLine || !HasAnySelectableSpan(styled))
            {
                continue;
            }

            if (singleCell)
            {
                ColumnRange? cellCols = GetCellSelectionColumnsForLine(line, styled, selection, cellIndex);
                if (cellCols is not { IsEmpty: false } c)
                {
                    continue;
                }

                string part = ExtractSelectableLineSlice(styled, c.StartColumn, c.EndColumn);
                if (part.Length == 0)
                {
                    continue;
                }

                if (wroteAny && sb.Length > 0 && !char.IsWhiteSpace(sb[^1]) && !char.IsWhiteSpace(part[0]))
                {
                    sb.Append(' ');
                }

                sb.Append(part);
                wroteAny = true;
                continue;
            }

            int colStart = line == startLine ? selection.Start.Column : 0;
            int colEnd = line == endLine ? selection.End.Column : styled.PlainTextLength;
            string extracted = ExtractSelectableLineSlice(styled, colStart, colEnd);
            if (extracted.Length == 0 && IsTableDataRow(styled))
            {
                continue;
            }

            if (wroteAny)
            {
                sb.Append('\n');
            }

            sb.Append(extracted);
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
        bool singleCell = TryGetSingleTableCellSelection(selection, wrapped, out int cellIndex);

        for (int lineIdx = startLine; lineIdx <= endLine; lineIdx++)
        {
            StyledLine line = wrapped.Lines[lineIdx];
            int colStart;
            int colEnd;
            if (singleCell)
            {
                ColumnRange? cellCols = GetCellSelectionColumnsForLine(lineIdx, line, selection, cellIndex);
                if (cellCols is not { IsEmpty: false } c)
                {
                    continue;
                }

                colStart = c.StartColumn;
                colEnd = c.EndColumn;
            }
            else
            {
                int plainLen = line.PlainTextLength;
                colStart = lineIdx == startLine ? Math.Clamp(selection.Start.Column, 0, plainLen) : 0;
                colEnd = lineIdx == endLine ? Math.Clamp(selection.End.Column, 0, plainLen) : plainLen;
            }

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

    private static bool HasAnySelectableSpan(StyledLine line)
    {
        ReadOnlySpan<StyledSpan> spans = line.Spans.Span;
        for (int i = 0; i < spans.Length; i++)
        {
            if (spans[i].Length > 0 && !spans[i].Style.Flags.HasFlag(TextStyleFlags.NonSelectable))
            {
                return true;
            }
        }

        return false;
    }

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

        bool isTableRow = IsTableDataRow(line);
        var sb = new StringBuilder(end - start);
        int cursor = 0;
        bool sawCellDividerSinceLastText = false;

        for (int i = 0; i < spans.Length; i++)
        {
            StyledSpan span = spans[i];
            int spanLen = span.Length;
            int spanEnd = cursor + spanLen;
            bool nonSelectable = span.Style.Flags.HasFlag(TextStyleFlags.NonSelectable)
                || (span.Source is null && span.Style.Foreground == ColorSlot.Border);

            if (nonSelectable)
            {
                if (isTableRow && sb.Length > 0 && spanEnd > start && cursor < end && span.TextSpan.IndexOf('│') >= 0)
                {
                    sawCellDividerSinceLastText = true;
                }
            }
            else if (spanEnd > start && cursor < end)
            {
                int localS = Math.Max(0, start - cursor);
                int localE = Math.Min(spanLen, end - cursor);
                if (localE > localS)
                {
                    if (sawCellDividerSinceLastText)
                    {
                        sb.Append('\t');
                        sawCellDividerSinceLastText = false;
                    }

                    sb.Append(span.TextSpan.Slice(localS, localE - localS));
                }
            }

            cursor = spanEnd;
        }

        return sb.ToString();
    }

    private static bool TryGetSingleTableCellSelection(TextSelection selection, DocumentLayout wrapped, out int cellIndex)
    {
        cellIndex = -1;
        int startLine = selection.Start.Line;
        int endLine = selection.End.Line;
        if (startLine < 0 || endLine >= wrapped.Lines.Count || startLine > endLine)
        {
            return false;
        }

        if (!TryFindTableCellAtColumn(wrapped.Lines[startLine], selection.Start.Column, out TableCellBounds startCell))
        {
            return false;
        }

        if (startLine == endLine)
        {
            if (!TryFindTableCellAtColumn(wrapped.Lines[endLine], selection.End.Column, out TableCellBounds sameLineEndCell)
                || sameLineEndCell.CellIndex != startCell.CellIndex)
            {
                return false;
            }

            cellIndex = startCell.CellIndex;
            return true;
        }

        if (!TryFindTableCellAtColumn(wrapped.Lines[endLine], selection.End.Column, out TableCellBounds endCell)
            || endCell.CellIndex != startCell.CellIndex)
        {
            return false;
        }

        // Consecutive table data rows share a logical row; horizontal dividers separate different logical rows.
        for (int l = startLine + 1; l < endLine; l++)
        {
            if (!IsTableDataRow(wrapped.Lines[l]))
            {
                return false;
            }
        }

        cellIndex = startCell.CellIndex;
        return true;
    }

    private static ColumnRange? GetCellSelectionColumnsForLine(
        int visualLineIndex,
        StyledLine line,
        TextSelection selection,
        int cellIndex)
    {
        if (!TryGetTableCellByIndex(line, cellIndex, out TableCellBounds cell)
            || cell.ContentEndColumn <= cell.ContentStartColumn)
        {
            return null;
        }

        int startCol = visualLineIndex == selection.Start.Line
            ? Math.Clamp(selection.Start.Column, cell.ContentStartColumn, cell.ContentEndColumn)
            : cell.ContentStartColumn;
        int endCol = visualLineIndex == selection.End.Line
            ? Math.Clamp(selection.End.Column, startCol, cell.ContentEndColumn)
            : cell.ContentEndColumn;
        return endCol > startCol ? new ColumnRange(startCol, endCol) : null;
    }

    private static bool IsTableDataRow(StyledLine line)
    {
        if (line.CodeBlockId is not null || line.IsCodeFrameLine)
        {
            return false;
        }

        ReadOnlySpan<StyledSpan> spans = line.Spans.Span;
        int barCount = 0;
        for (int i = 0; i < spans.Length; i++)
        {
            StyledSpan span = spans[i];
            if (span.Source is null && span.Style.Foreground == ColorSlot.Border && span.TextSpan.IndexOf('│') >= 0)
            {
                barCount++;
                if (barCount >= 2)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool TryFindTableCellAtColumn(StyledLine line, int column, out TableCellBounds cell)
        => TryScanTableCells(line, targetCellIndex: -1, targetColumn: column, out cell);

    private static bool TryGetTableCellByIndex(StyledLine line, int cellIndex, out TableCellBounds cell)
        => TryScanTableCells(line, targetCellIndex: cellIndex, targetColumn: -1, out cell);

    private static bool TryScanTableCells(StyledLine line, int targetCellIndex, int targetColumn, out TableCellBounds result)
    {
        result = default;
        if (line.CodeBlockId is not null || line.IsCodeFrameLine)
        {
            return false;
        }

        ReadOnlySpan<StyledSpan> spans = line.Spans.Span;
        int cursor = 0;
        int prevBarCol = -1;
        int cellInnerStart = -1;
        int contentStart = -1;
        int contentEnd = -1;
        int currentCellIndex = 0;

        for (int i = 0; i < spans.Length; i++)
        {
            StyledSpan span = spans[i];
            ReadOnlySpan<char> text = span.TextSpan;
            int spanLen = text.Length;
            bool isTableBar = span.Source is null && span.Style.Foreground == ColorSlot.Border;
            int barRel = isTableBar ? text.IndexOf('│') : -1;

            if (barRel >= 0)
            {
                int barCol = cursor + barRel;
                if (prevBarCol >= 0)
                {
                    int innerEnd = Math.Max(cellInnerStart, barCol - 1);
                    int cStart = contentStart >= 0 ? contentStart : cellInnerStart;
                    int cEnd = contentEnd >= 0 ? contentEnd : cStart;

                    bool matched = targetCellIndex >= 0
                        ? currentCellIndex == targetCellIndex
                        : targetColumn >= prevBarCol + 1 && targetColumn <= barCol;
                    if (matched)
                    {
                        result = new TableCellBounds(currentCellIndex, cellInnerStart, innerEnd, cStart, cEnd);
                        return true;
                    }

                    currentCellIndex++;
                }

                prevBarCol = barCol;
                cellInnerStart = cursor + spanLen;
                contentStart = -1;
                contentEnd = -1;
            }
            else if (prevBarCol >= 0)
            {
                for (int k = 0; k < spanLen; k++)
                {
                    if (span.Source is not null || !char.IsWhiteSpace(text[k]))
                    {
                        if (contentStart < 0)
                        {
                            contentStart = cursor + k;
                        }

                        contentEnd = cursor + k + 1;
                    }
                }
            }

            cursor += spanLen;
        }

        return false;
    }

    private readonly record struct TableCellBounds(
        int CellIndex,
        int InnerStartColumn,
        int InnerEndColumn,
        int ContentStartColumn,
        int ContentEndColumn);
}
