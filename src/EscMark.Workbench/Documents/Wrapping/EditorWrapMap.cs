using EscMark.Markdown.Abstractions;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Syntax;
using EscMark.Markdown.Abstractions.Tables;
using EscMark.Workbench.Abstractions.Views.Document;

namespace EscMark.Workbench.Documents.Wrapping;

/// <summary>
/// Soft-wraps syntax-highlighted <see cref="IReadOnlyTextBuffer"/> lines with per-line incremental
/// wrapping cache and O(1) coordinate mapping.
/// </summary>
internal sealed class EditorWrapMap
{
    private readonly List<WrappedEditorRow> _rows = [];
    private readonly List<EditorTableRegion> _tables = [];
    private readonly Dictionary<EditorTableId, (int FirstVisualRow, int LastContentVisualRow, int LastBlockVisualRow, int MaxContentColumns)> _tableRanges = [];
    private readonly List<CachedLineEntry> _lineCache = [];
    private int[] _lineToFirstVisualRow = [0];
    private int? _builtVersion;
    private int? _builtColumns;
    private bool _builtWordWrap;
    private bool _builtScrollEditorTables = true;

    /// <inheritdoc/>
    public IReadOnlyList<WrappedEditorRow> Rows => _rows;

    /// <inheritdoc/>
    public IReadOnlyList<EditorTableRegion> Tables => _tables;

    /// <inheritdoc/>
    public void EnsureUpdated(IReadOnlyTextBuffer buffer, IMarkdownDocument document, int columns, bool wordWrap, bool scrollEditorTables = true)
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
        _builtVersion = buffer.Version;
        _builtColumns = clampedCols;
        _builtWordWrap = wordWrap;
        _builtScrollEditorTables = scrollEditorTables;
        RebuildRows(buffer.Lines, document, clampedCols, wordWrap, scrollEditorTables, geometryChanged);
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

        int line = Math.Clamp(position.Line, 0, Math.Max(0, _lineCache.Count - 1));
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
        _lineCache.Clear();
    }

    private void RebuildRows(
        IReadOnlyList<string> lines,
        IMarkdownDocument document,
        int clampedCols,
        bool wordWrap,
        bool scrollEditorTables,
        bool geometryChanged)
    {
        int lineCount = lines.Count;
        if (_lineToFirstVisualRow.Length < lineCount)
        {
            _lineToFirstVisualRow = new int[Math.Max(lineCount, _lineToFirstVisualRow.Length * 2)];
        }

        _rows.Clear();
        _tables.Clear();
        _tableRanges.Clear();
        IReadOnlyList<EditorTableRegion> tables = document.Tables;
        for (int i = 0; i < tables.Count; i++)
        {
            _tables.Add(tables[i]);
        }

        DocumentHighlight highlight = document.Highlight();
        int tableIdx = 0;
        int activeTableStartVisRow = 0;
        int activeTableMaxCols = 0;

        for (int lineIdx = 0; lineIdx < lineCount; lineIdx++)
        {
            IReadOnlyList<StyledSpan> spans = highlight.GetLineSpans(lineIdx);
            while (tableIdx < _tables.Count && _tables[tableIdx].Lines.EndLine <= lineIdx)
            {
                tableIdx++;
            }

            EditorTableRegion? activeTable = tableIdx < _tables.Count && _tables[tableIdx].Lines.Contains(lineIdx)
                ? _tables[tableIdx]
                : null;

            if (scrollEditorTables && activeTable is not null)
            {
                _lineToFirstVisualRow[lineIdx] = _rows.Count;
                if (lineIdx == activeTable.Lines.StartLine)
                {
                    activeTableStartVisRow = _rows.Count;
                    activeTableMaxCols = 0;
                }

                string line = lines[lineIdx];
                activeTableMaxCols = Math.Max(activeTableMaxCols, line.Length);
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

                CachedLineEntry tableEntry = new()
                {
                    LineRef = line,
                    Spans = spans,
                    WrappedRows = null,
                };
                if (lineIdx < _lineCache.Count)
                {
                    _lineCache[lineIdx] = tableEntry;
                }
                else
                {
                    _lineCache.Add(tableEntry);
                }

                if (lineIdx == activeTable.Lines.EndLine - 1)
                {
                    int lastContentVisRow = _rows.Count - 1;
                    int visibleCols = Math.Max(8, clampedCols - 2);
                    if (activeTableMaxCols > visibleCols)
                    {
                        _rows.Add(new WrappedEditorRow
                        {
                            LogicalLine = lineIdx,
                            StartColumn = 0,
                            Length = 0,
                            IsFirstRowOfLine = false,
                            Spans = [],
                            TableId = activeTable.Id,
                            IsTableScrollbarRow = true,
                        });
                    }

                    int lastBlockVisRow = _rows.Count - 1;
                    _tableRanges[activeTable.Id] = (activeTableStartVisRow, lastContentVisRow, lastBlockVisRow, activeTableMaxCols);
                    tableIdx++;
                }

                continue;
            }

            ProcessLine(lineIdx, lines[lineIdx], spans, clampedCols, wordWrap, geometryChanged);
        }

        if (_lineCache.Count > lineCount)
        {
            _lineCache.RemoveRange(lineCount, _lineCache.Count - lineCount);
        }

        if (_rows.Count == 0)
        {
            _rows.Add(new WrappedEditorRow { LogicalLine = 0, StartColumn = 0, Length = 0, IsFirstRowOfLine = true, Spans = [] });
        }

        if (!scrollEditorTables && lineCount > 0)
        {
            for (int i = 0; i < _tables.Count; i++)
            {
                EditorTableRegion table = _tables[i];
                int startLine = Math.Clamp(table.Lines.StartLine, 0, lineCount - 1);
                int endLine = Math.Clamp(Math.Max(startLine, table.Lines.EndLine - 1), startLine, lineCount - 1);
                int firstVisRow = _lineToFirstVisualRow[startLine];
                int lastVisRow = _lineToFirstVisualRow[endLine];
                while (lastVisRow + 1 < _rows.Count && _rows[lastVisRow + 1].LogicalLine == endLine)
                {
                    lastVisRow++;
                }

                int maxCols = 0;
                for (int l = startLine; l <= endLine; l++)
                {
                    maxCols = Math.Max(maxCols, lines[l].Length);
                }

                _tableRanges[table.Id] = (firstVisRow, lastVisRow, lastVisRow, maxCols);
            }
        }
    }

    private void ProcessLine(
        int lineIdx,
        string line,
        IReadOnlyList<StyledSpan> spans,
        int clampedCols,
        bool wordWrap,
        bool geometryChanged)
    {
        _lineToFirstVisualRow[lineIdx] = _rows.Count;
        if (!geometryChanged && lineIdx < _lineCache.Count)
        {
            CachedLineEntry cached = _lineCache[lineIdx];
            if (ReferenceEquals(cached.LineRef, line)
                && cached.WrappedRows is not null
                && SpansEqual(cached.Spans, spans))
            {
                _rows.AddRange(cached.WrappedRows);
                return;
            }
        }

        WrappedEditorRow[] wrapped = WrapLine(lineIdx, line, spans, clampedCols, wordWrap);
        CachedLineEntry entry = new()
        {
            LineRef = line,
            Spans = spans,
            WrappedRows = wrapped,
        };
        if (lineIdx < _lineCache.Count)
        {
            _lineCache[lineIdx] = entry;
        }
        else
        {
            _lineCache.Add(entry);
        }

        _rows.AddRange(wrapped);
    }

    private static bool SpansEqual(IReadOnlyList<StyledSpan> left, IReadOnlyList<StyledSpan> right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left.Count != right.Count)
        {
            return false;
        }

        for (int i = 0; i < left.Count; i++)
        {
            if (left[i] != right[i])
            {
                return false;
            }
        }

        return true;
    }

    private static WrappedEditorRow[] WrapLine(int lineIdx, string line, IReadOnlyList<StyledSpan> spans, int clampedCols, bool wordWrap)
    {
        if (!wordWrap || line.Length <= clampedCols)
        {
            return [new WrappedEditorRow { LogicalLine = lineIdx, StartColumn = 0, Length = line.Length, IsFirstRowOfLine = true, Spans = spans }];
        }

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

        return [.. built];
    }

    private static int FindWrapTake(string line, int offset, int clampedCols)
    {
        int breakPos = line.LastIndexOf(' ', offset + clampedCols, clampedCols);
        return breakPos > offset ? (breakPos - offset) + 1 : clampedCols;
    }

    private static List<StyledSpan> SliceSpans(IReadOnlyList<StyledSpan> lineSpans, int start, int length)
    {
        int end = start + length;
        List<StyledSpan> result = new(Math.Min(lineSpans.Count, 8));
        int cursor = 0;
        for (int i = 0; i < lineSpans.Count; i++)
        {
            StyledSpan span = lineSpans[i];
            int spanEnd = cursor + span.Text.Length;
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
            int sliceEnd = Math.Min(span.Text.Length, end - cursor);
            if (sliceEnd > sliceStart)
            {
                result.Add(sliceStart == 0 && sliceEnd == span.Text.Length ? span : span with { Text = span.Text[sliceStart..sliceEnd] });
            }

            cursor = spanEnd;
        }

        return result;
    }

    private sealed class CachedLineEntry
    {
        public required string LineRef { get; init; }
        public required IReadOnlyList<StyledSpan> Spans { get; init; }
        public required WrappedEditorRow[]? WrappedRows { get; init; }
    }
}
