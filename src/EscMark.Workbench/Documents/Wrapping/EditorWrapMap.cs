using EscMark.Markdown.Abstractions;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Syntax;
using EscMark.Markdown.Abstractions.Tables;
using EscMark.Workbench.Abstractions.Views.Document;

namespace EscMark.Workbench.Documents.Wrapping;

/// <summary>
/// Soft-wraps syntax-highlighted <see cref="IReadOnlyTextBuffer"/> lines with O(1) incremental single-line updates,
/// flat struct storage, and O(1) coordinate mapping.
/// </summary>
internal sealed class EditorWrapMap
{
    private readonly List<WrappedEditorRow> _rows = [];
    private readonly List<EditorTableRegion> _tables = [];
    private readonly Dictionary<EditorTableId, (int FirstVisualRow, int LastContentVisualRow, int LastBlockVisualRow, int MaxContentColumns)> _tableRanges = [];
    private int[] _lineToFirstVisualRow = [0];
    private int[] _lineVisualRowCounts = [0];
    private int _builtLineCount;
    private int _pipeTableCount;
    private int? _builtVersion;
    private int? _builtColumns;
    private bool _builtWordWrap;
    private bool _builtScrollEditorTables = true;

    /// <inheritdoc/>
    public IReadOnlyList<WrappedEditorRow> Rows => _rows;

    /// <inheritdoc/>
    public IReadOnlyList<EditorTableRegion> Tables => _tables;

    /// <inheritdoc/>
    public void EnsureUpdated(
        IReadOnlyTextBuffer buffer,
        IMarkdownDocument document,
        int columns,
        bool wordWrap,
        bool scrollEditorTables = true,
        int editedStartLine = -1,
        int editedOldLineCount = 0,
        int editedNewLineCount = 0,
        bool mayAffectTables = true)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentNullException.ThrowIfNull(document);
        int clampedCols = Math.Max(16, columns);
        if (_builtVersion == buffer.Version
            && _builtColumns == clampedCols
            && _builtWordWrap == wordWrap
            && _builtScrollEditorTables == scrollEditorTables)
        {
            return;
        }

        bool geometryChanged = _builtColumns != clampedCols
            || _builtWordWrap != wordWrap
            || _builtScrollEditorTables != scrollEditorTables;

        bool canPatchSingleLine = !geometryChanged
            && _builtVersion is not null
            && !mayAffectTables
            && editedStartLine >= 0
            && editedOldLineCount == 1
            && editedNewLineCount == 1
            && buffer.LineCount == _builtLineCount
            && editedStartLine < _builtLineCount;

        _builtVersion = buffer.Version;
        _builtColumns = clampedCols;
        _builtWordWrap = wordWrap;
        _builtScrollEditorTables = scrollEditorTables;

        if (canPatchSingleLine && TryPatchSingleLine(editedStartLine, buffer.Lines[editedStartLine], document, clampedCols, wordWrap, scrollEditorTables))
        {
            return;
        }

        RebuildRows(buffer.Lines, document, clampedCols, wordWrap, scrollEditorTables);
    }

    /// <summary>Returns the visual row range and max column width for <paramref name="table"/>.</summary>
    public (int FirstVisualRow, int LastContentVisualRow, int LastBlockVisualRow, int MaxContentColumns) GetTableVisualRowRange(EditorTableRegion table)
    {
        ArgumentNullException.ThrowIfNull(table);
        if (_tableRanges.TryGetValue(table.Id, out var range))
        {
            return range;
        }

        int maxRow = Math.Max(0, _rows.Count - 1);
        int first = Math.Clamp(table.Lines.StartLine, 0, maxRow);
        int last = Math.Clamp(Math.Max(table.Lines.StartLine, table.Lines.EndLine - 1), first, maxRow);
        return (first, last, last, 0);
    }

    /// <inheritdoc/>
    public (int VisualRow, int VisualColumn) ToVisual(TextPosition position)
    {
        if (_rows.Count == 0)
        {
            return (0, 0);
        }

        int line = Math.Clamp(position.Line, 0, Math.Max(0, _builtLineCount - 1));
        int startIdx = line < _lineToFirstVisualRow.Length ? _lineToFirstVisualRow[line] : 0;
        for (int i = startIdx; i < _rows.Count; i++)
        {
            WrappedEditorRow row = _rows[i];
            if (row.IsTableScrollbarRow)
            {
                continue;
            }

            if (row.LogicalLine != position.Line)
            {
                break;
            }

            bool isLastForLine = i + 1 >= _rows.Count
                || _rows[i + 1].IsTableScrollbarRow
                || _rows[i + 1].LogicalLine != position.Line;
            if (position.Column < row.StartColumn + row.Length || isLastForLine)
            {
                return (i, Math.Clamp(position.Column - row.StartColumn, 0, row.Length));
            }
        }

        return (0, 0);
    }

    /// <inheritdoc/>
    public TextPosition ToLogical(int visualRow, int visualColumn)
    {
        if (_rows.Count == 0)
        {
            return TextPosition.Zero;
        }

        WrappedEditorRow row = _rows[Math.Clamp(visualRow, 0, _rows.Count - 1)];
        if (row.IsTableScrollbarRow)
        {
            return new TextPosition(row.LogicalLine, 0);
        }

        return new TextPosition(row.LogicalLine, row.StartColumn + Math.Clamp(visualColumn, 0, row.Length));
    }

    /// <inheritdoc/>
    public TextPosition MoveVisualVertical(TextPosition current, int deltaVisualRows)
    {
        (int visRow, int visCol) = ToVisual(current);
        int maxRow = Math.Max(0, _rows.Count - 1);
        int targetRow = Math.Clamp(visRow + deltaVisualRows, 0, maxRow);
        if (targetRow < _rows.Count && _rows[targetRow].IsTableScrollbarRow)
        {
            int step = deltaVisualRows >= 0 ? 1 : -1;
            int stepped = Math.Clamp(targetRow + step, 0, maxRow);
            if (_rows[stepped].IsTableScrollbarRow)
            {
                stepped = Math.Clamp(targetRow - step, 0, maxRow);
            }

            targetRow = stepped;
        }

        return ToLogical(targetRow, visCol);
    }

    /// <inheritdoc/>
    public void Invalidate()
    {
        _builtVersion = null;
        _builtLineCount = 0;
    }

    private EditorTableRegion? FindScrollableBlockAtLine(int lineIdx)
    {
        EditorTableRegion? found = BinarySearchRegion(0, _pipeTableCount, lineIdx);
        if (found is not null)
        {
            return found;
        }

        return BinarySearchRegion(_pipeTableCount, _tables.Count, lineIdx);
    }

    private EditorTableRegion? BinarySearchRegion(int startInclusive, int endExclusive, int lineIdx)
    {
        int lo = startInclusive;
        int hi = endExclusive - 1;
        while (lo <= hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            EditorTableRegion region = _tables[mid];
            if (lineIdx < region.Lines.StartLine)
            {
                hi = mid - 1;
            }
            else if (lineIdx >= region.Lines.EndLine)
            {
                lo = mid + 1;
            }
            else
            {
                return region;
            }
        }

        return null;
    }

    private bool TryPatchSingleLine(
        int lineIdx,
        string line,
        IMarkdownDocument document,
        int clampedCols,
        bool wordWrap,
        bool scrollEditorTables)
    {
        EditorTableRegion? activeBlock = scrollEditorTables ? FindScrollableBlockAtLine(lineIdx) : null;
        if (activeBlock is not null)
        {
            return TryPatchScrollableBlockLine(lineIdx, line, document, clampedCols, activeBlock);
        }

        DocumentHighlight highlight = document.Highlight();
        ReadOnlyMemory<StyledSpan> spans = highlight.GetLineSpans(lineIdx);
        int firstVis = _lineToFirstVisualRow[lineIdx];
        int oldRowCount = _lineVisualRowCounts[lineIdx];

        if (!wordWrap || line.Length <= clampedCols)
        {
            WrappedEditorRow single = new()
            {
                LogicalLine = lineIdx,
                StartColumn = 0,
                Length = line.Length,
                IsFirstRowOfLine = true,
                Spans = spans,
            };

            if (oldRowCount == 1)
            {
                _rows[firstVis] = single;
                return true;
            }

            _rows[firstVis] = single;
            int removeCount = oldRowCount - 1;
            if (removeCount > 0)
            {
                _rows.RemoveRange(firstVis + 1, removeCount);
                ShiftLineRowOffsetsAfter(lineIdx, -removeCount);
            }

            _lineVisualRowCounts[lineIdx] = 1;
            return true;
        }

        List<WrappedEditorRow> replacement = BuildWrappedRows(lineIdx, line, spans, clampedCols);
        int newRowCount = replacement.Count;
        if (newRowCount == oldRowCount)
        {
            for (int i = 0; i < newRowCount; i++)
            {
                _rows[firstVis + i] = replacement[i];
            }

            return true;
        }

        _rows.RemoveRange(firstVis, oldRowCount);
        _rows.InsertRange(firstVis, replacement);
        _lineVisualRowCounts[lineIdx] = newRowCount;
        ShiftLineRowOffsetsAfter(lineIdx, newRowCount - oldRowCount);
        return true;
    }

    private bool TryPatchScrollableBlockLine(
        int lineIdx,
        string line,
        IMarkdownDocument document,
        int clampedCols,
        EditorTableRegion block)
    {
        if (!_tableRanges.TryGetValue(block.Id, out var range))
        {
            return false;
        }

        int firstVis = _lineToFirstVisualRow[lineIdx];
        if (firstVis < 0 || firstVis >= _rows.Count)
        {
            return false;
        }

        WrappedEditorRow oldRow = _rows[firstVis];
        if (oldRow.IsTableScrollbarRow || oldRow.TableId != block.Id)
        {
            return false;
        }

        int newLen = line.Length;
        int maxCols = range.MaxContentColumns;
        if (newLen > maxCols)
        {
            maxCols = newLen;
        }
        else if (oldRow.Length == maxCols && newLen < maxCols)
        {
            maxCols = newLen;
            for (int r = range.FirstVisualRow; r <= range.LastContentVisualRow; r++)
            {
                if (r != firstVis)
                {
                    maxCols = Math.Max(maxCols, _rows[r].Length);
                }
            }
        }

        bool hadScrollbar = range.LastBlockVisualRow > range.LastContentVisualRow;
        int visibleCols = Math.Max(8, clampedCols - 2);
        bool needsScrollbar = maxCols > visibleCols;
        if (hadScrollbar != needsScrollbar)
        {
            return false;
        }

        DocumentHighlight highlight = document.Highlight();
        _rows[firstVis] = new WrappedEditorRow
        {
            LogicalLine = lineIdx,
            StartColumn = 0,
            Length = newLen,
            IsFirstRowOfLine = true,
            Spans = highlight.GetLineSpans(lineIdx),
            TableId = block.Id,
            IsTableScrollbarRow = false,
        };
        if (maxCols != range.MaxContentColumns)
        {
            _tableRanges[block.Id] = (range.FirstVisualRow, range.LastContentVisualRow, range.LastBlockVisualRow, maxCols);
        }

        return true;
    }

    private void ShiftLineRowOffsetsAfter(int editedLineIdx, int delta)
    {
        if (delta == 0)
        {
            return;
        }

        for (int i = editedLineIdx + 1; i < _builtLineCount; i++)
        {
            _lineToFirstVisualRow[i] += delta;
        }

        if (_tables.Count > 0)
        {
            for (int i = 0; i < _tables.Count; i++)
            {
                EditorTableRegion t = _tables[i];
                if (t.Lines.StartLine > editedLineIdx && _tableRanges.TryGetValue(t.Id, out var r))
                {
                    _tableRanges[t.Id] = (r.FirstVisualRow + delta, r.LastContentVisualRow + delta, r.LastBlockVisualRow + delta, r.MaxContentColumns);
                }
            }
        }
    }

    private void RebuildRows(
        IReadOnlyList<string> lines,
        IMarkdownDocument document,
        int clampedCols,
        bool wordWrap,
        bool scrollEditorTables)
    {
        int lineCount = lines.Count;
        if (_lineToFirstVisualRow.Length < lineCount)
        {
            int nextCap = Math.Max(lineCount, _lineToFirstVisualRow.Length * 2);
            _lineToFirstVisualRow = new int[nextCap];
            _lineVisualRowCounts = new int[nextCap];
        }

        _rows.Clear();
        if (_rows.Capacity < lineCount)
        {
            _rows.Capacity = lineCount + Math.Min(lineCount / 4, 4096);
        }

        _tables.Clear();
        _tableRanges.Clear();
        IReadOnlyList<EditorTableRegion> tables = document.Tables;
        for (int i = 0; i < tables.Count; i++)
        {
            _tables.Add(tables[i]);
        }

        int pipeTableCount = _tables.Count;
        _pipeTableCount = pipeTableCount;
        AppendCodeFenceRegions(lines, pipeTableCount);
        int totalBlockCount = _tables.Count;

        DocumentHighlight highlight = document.Highlight();
        ReadOnlySpan<StyledTextRow> hlRows = highlight.LineMemory.Span;
        bool useFastHl = hlRows.Length == lineCount;

        int tableIdx = 0;
        int fenceIdx = pipeTableCount;
        int activeBlockStartVisRow = 0;
        int activeBlockMaxCols = 0;

        for (int lineIdx = 0; lineIdx < lineCount; lineIdx++)
        {
            ReadOnlyMemory<StyledSpan> spans = useFastHl ? hlRows[lineIdx].Spans : highlight.GetLineSpans(lineIdx);
            while (tableIdx < pipeTableCount && _tables[tableIdx].Lines.EndLine <= lineIdx)
            {
                tableIdx++;
            }

            while (fenceIdx < totalBlockCount && _tables[fenceIdx].Lines.EndLine <= lineIdx)
            {
                fenceIdx++;
            }

            EditorTableRegion? activeTable = tableIdx < pipeTableCount && _tables[tableIdx].Lines.Contains(lineIdx)
                ? _tables[tableIdx]
                : fenceIdx < totalBlockCount && _tables[fenceIdx].Lines.Contains(lineIdx)
                    ? _tables[fenceIdx]
                    : null;

            if (scrollEditorTables && activeTable is not null)
            {
                int rowStartIdx = _rows.Count;
                _lineToFirstVisualRow[lineIdx] = rowStartIdx;
                if (lineIdx == activeTable.Lines.StartLine)
                {
                    activeBlockStartVisRow = rowStartIdx;
                    activeBlockMaxCols = 0;
                }

                string line = lines[lineIdx];
                activeBlockMaxCols = Math.Max(activeBlockMaxCols, line.Length);
                _rows.Add(new WrappedEditorRow
                {
                    LogicalLine = lineIdx,
                    StartColumn = 0,
                    Length = line.Length,
                    IsFirstRowOfLine = true,
                    Spans = spans,
                    TableId = activeTable.Id,
                    IsTableScrollbarRow = false,
                });

                if (lineIdx == activeTable.Lines.EndLine - 1)
                {
                    int lastContentVisRow = _rows.Count - 1;
                    int visibleCols = Math.Max(8, clampedCols - 2);
                    if (activeBlockMaxCols > visibleCols)
                    {
                        _rows.Add(new WrappedEditorRow
                        {
                            LogicalLine = lineIdx,
                            StartColumn = 0,
                            Length = 0,
                            IsFirstRowOfLine = false,
                            Spans = ReadOnlyMemory<StyledSpan>.Empty,
                            TableId = activeTable.Id,
                            IsTableScrollbarRow = true,
                        });
                    }

                    int lastBlockVisRow = _rows.Count - 1;
                    _tableRanges[activeTable.Id] = (activeBlockStartVisRow, lastContentVisRow, lastBlockVisRow, activeBlockMaxCols);
                    if (activeTable.IsCodeFence)
                    {
                        fenceIdx++;
                    }
                    else
                    {
                        tableIdx++;
                    }
                }

                _lineVisualRowCounts[lineIdx] = _rows.Count - rowStartIdx;
                continue;
            }

            int startVis = _rows.Count;
            _lineToFirstVisualRow[lineIdx] = startVis;
            string lineText = lines[lineIdx];
            if (!wordWrap || lineText.Length <= clampedCols)
            {
                _rows.Add(new WrappedEditorRow
                {
                    LogicalLine = lineIdx,
                    StartColumn = 0,
                    Length = lineText.Length,
                    IsFirstRowOfLine = true,
                    Spans = spans,
                });
                _lineVisualRowCounts[lineIdx] = 1;
            }
            else
            {
                AppendWrappedRows(lineIdx, lineText, spans, clampedCols);
                _lineVisualRowCounts[lineIdx] = _rows.Count - startVis;
            }
        }

        _builtLineCount = lineCount;

        if (_rows.Count == 0)
        {
            _rows.Add(new WrappedEditorRow
            {
                LogicalLine = 0,
                StartColumn = 0,
                Length = 0,
                IsFirstRowOfLine = true,
                Spans = ReadOnlyMemory<StyledSpan>.Empty,
            });
        }

        if (!scrollEditorTables && lineCount > 0)
        {
            for (int i = 0; i < _tables.Count; i++)
            {
                EditorTableRegion table = _tables[i];
                int startLine = Math.Clamp(table.Lines.StartLine, 0, lineCount - 1);
                int endLine = Math.Clamp(Math.Max(startLine, table.Lines.EndLine - 1), startLine, lineCount - 1);
                int firstVisRow = _lineToFirstVisualRow[startLine];
                int lastVisRow = _lineToFirstVisualRow[endLine] + Math.Max(0, _lineVisualRowCounts[endLine] - 1);

                int maxCols = 0;
                for (int l = startLine; l <= endLine; l++)
                {
                    maxCols = Math.Max(maxCols, lines[l].Length);
                }

                _tableRanges[table.Id] = (firstVisRow, lastVisRow, lastVisRow, maxCols);
            }
        }
    }

    private void AppendWrappedRows(int lineIdx, string line, ReadOnlyMemory<StyledSpan> spans, int clampedCols)
    {
        int offset = 0;
        while (offset < line.Length)
        {
            int remaining = line.Length - offset;
            int take = remaining <= clampedCols
                ? remaining
                : FindWrapTake(line, offset, clampedCols);
            _rows.Add(new WrappedEditorRow
            {
                LogicalLine = lineIdx,
                StartColumn = offset,
                Length = take,
                IsFirstRowOfLine = offset == 0,
                Spans = SliceSpans(spans, offset, take),
            });
            offset += take;
        }
    }

    private static List<WrappedEditorRow> BuildWrappedRows(int lineIdx, string line, ReadOnlyMemory<StyledSpan> spans, int clampedCols)
    {
        List<WrappedEditorRow> built = [];
        int offset = 0;
        while (offset < line.Length)
        {
            int remaining = line.Length - offset;
            int take = remaining <= clampedCols
                ? remaining
                : FindWrapTake(line, offset, clampedCols);
            built.Add(new WrappedEditorRow
            {
                LogicalLine = lineIdx,
                StartColumn = offset,
                Length = take,
                IsFirstRowOfLine = offset == 0,
                Spans = SliceSpans(spans, offset, take),
            });
            offset += take;
        }

        return built;
    }

    private void AppendCodeFenceRegions(IReadOnlyList<string> lines, int idStart)
    {
        int nextId = idStart;
        int count = lines.Count;
        int i = 0;
        while (i < count)
        {
            if (TryMatchFenceOpen(lines[i].AsSpan(), out char marker, out int markerLen))
            {
                int start = i;
                int end = i + 1;
                while (end < count)
                {
                    if (IsFenceClose(lines[end].AsSpan(), marker, markerLen))
                    {
                        end++;
                        break;
                    }

                    end++;
                }

                _tables.Add(new EditorTableRegion
                {
                    Id = new EditorTableId(nextId++),
                    Lines = new LineRange(start, end),
                    HeaderLine = start,
                    DelimiterLine = start,
                    NeedsFormatting = false,
                    IsCodeFence = true,
                });
                i = end;
                continue;
            }

            i++;
        }
    }

    private static bool TryMatchFenceOpen(ReadOnlySpan<char> rawLine, out char marker, out int length)
    {
        marker = '\0';
        length = 0;
        ReadOnlySpan<char> trimmed = StripOptionalQuotePrefix(rawLine).TrimStart();
        if (trimmed.Length < 3)
        {
            return false;
        }

        char ch = trimmed[0];
        if (ch is not ('`' or '~'))
        {
            return false;
        }

        int n = 0;
        while (n < trimmed.Length && trimmed[n] == ch)
        {
            n++;
        }

        if (n < 3)
        {
            return false;
        }

        if (ch == '`' && trimmed[n..].IndexOf('`') >= 0)
        {
            return false;
        }

        marker = ch;
        length = n;
        return true;
    }

    private static bool IsFenceClose(ReadOnlySpan<char> rawLine, char marker, int minLength)
    {
        ReadOnlySpan<char> trimmed = StripOptionalQuotePrefix(rawLine).Trim();
        if (trimmed.Length < minLength)
        {
            return false;
        }

        for (int i = 0; i < trimmed.Length; i++)
        {
            if (trimmed[i] != marker)
            {
                return false;
            }
        }

        return true;
    }

    private static ReadOnlySpan<char> StripOptionalQuotePrefix(ReadOnlySpan<char> line)
    {
        ReadOnlySpan<char> s = line;
        while (true)
        {
            ReadOnlySpan<char> t = s.TrimStart();
            if (t.Length > 0 && t[0] == '>')
            {
                s = t.Length > 1 && t[1] == ' ' ? t[2..] : t[1..];
                continue;
            }

            return s;
        }
    }

    private static int FindWrapTake(string line, int offset, int clampedCols)
    {
        int breakPos = line.LastIndexOf(' ', offset + clampedCols, clampedCols);
        return breakPos > offset ? (breakPos - offset) + 1 : clampedCols;
    }

    private static ReadOnlyMemory<StyledSpan> SliceSpans(ReadOnlyMemory<StyledSpan> lineSpansMem, int start, int length)
    {
        ReadOnlySpan<StyledSpan> lineSpans = lineSpansMem.Span;
        int end = start + length;
        StyledSpan[]? rented = null;
        int count = 0;
        int cursor = 0;

        for (int i = 0; i < lineSpans.Length; i++)
        {
            StyledSpan span = lineSpans[i];
            int spanEnd = cursor + span.Length;
            if (spanEnd <= start)
            {
                cursor = spanEnd;
                continue;
            }

            if (cursor >= end)
            {
                break;
            }

            int sliceStart = Math.Max(0, start - cursor);
            int sliceEnd = Math.Min(span.Length, end - cursor);
            if (sliceEnd > sliceStart)
            {
                StyledSpan sliced = sliceStart == 0 && sliceEnd == span.Length
                    ? span
                    : span.Slice(sliceStart, sliceEnd - sliceStart, span.Source);
                if (rented is null)
                {
                    rented = new StyledSpan[Math.Min(lineSpans.Length - i, 8)];
                }
                else if (count == rented.Length)
                {
                    Array.Resize(ref rented, rented.Length * 2);
                }

                rented[count++] = sliced;
            }

            cursor = spanEnd;
        }

        return count == 0 || rented is null
            ? ReadOnlyMemory<StyledSpan>.Empty
            : new ReadOnlyMemory<StyledSpan>(rented, 0, count);
    }
}
