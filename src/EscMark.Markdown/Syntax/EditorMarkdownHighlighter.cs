using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Syntax;
using EscMark.Markdown.Styling;
using EscMark.Markdown.Tables;

namespace EscMark.Markdown.Syntax;

/// <summary>
/// Highlights raw Markdown editor lines, including inline formatting, pipe tables, and backtick/tilde fenced code blocks.
/// Supports full parallel slab highlighting as well as O(1) incremental line-edit updates.
/// </summary>
internal sealed class EditorMarkdownHighlighter
{
    private const int ParallelLineThreshold = 512;

    private readonly SyntaxHighlighter _syntaxHighlighter;
    private readonly BlockLineHighlighter _blockHighlighter;

    public EditorMarkdownHighlighter(SyntaxHighlighter syntaxHighlighter)
    {
        ArgumentNullException.ThrowIfNull(syntaxHighlighter);
        _syntaxHighlighter = syntaxHighlighter;
        _blockHighlighter = new BlockLineHighlighter(new InlineMarkdownHighlighter());
    }

    public ChunkedHighlightRows HighlightDocument(string sourceText)
    {
        ArgumentNullException.ThrowIfNull(sourceText);
        if (sourceText.Length == 0)
        {
            return ChunkedHighlightRows.Empty;
        }

        ReadOnlyMemory<char> sourceMem = sourceText.AsMemory();
        List<Parsing.MarkdownBlockScanner.LineInfo> bounds = Parsing.MarkdownBlockScanner.SplitLineBounds(sourceText.AsSpan(), includeTrailingEmpty: true);
        int count = bounds.Count;
        if (count == 0)
        {
            return ChunkedHighlightRows.Empty;
        }

        ChunkedHighlightRows result = ChunkedHighlightRows.Allocate(count);
        if (count < ParallelLineThreshold || Environment.ProcessorCount <= 1)
        {
            SpanSlabArena arena = new(Math.Min(1536, Math.Max(256, count * 3)));
            HighlightRangeFromText(sourceMem, bounds, 0, count, SyntaxLineState.Initial, result, arena);
            return result;
        }

        int workers = Math.Clamp(Environment.ProcessorCount / 2, 2, 8);
        int chunkSize = Math.Max(256, (count + workers - 1) / workers);
        int chunkCount = (count + chunkSize - 1) / chunkSize;
        int[] chunkStarts = new int[chunkCount + 1];
        SyntaxLineState[] chunkStates = new SyntaxLineState[chunkCount];

        int actualChunks = BuildChunkBoundariesFromText(sourceText.AsSpan(), bounds, chunkSize, chunkStarts, chunkStates);

        Parallel.For(0, actualChunks, chunkIdx =>
        {
            int start = chunkStarts[chunkIdx];
            int end = chunkStarts[chunkIdx + 1];
            SpanSlabArena arena = new(Math.Min(1536, Math.Max(256, (end - start) * 3)));
            HighlightRangeFromText(sourceMem, bounds, start, end, chunkStates[chunkIdx], result, arena);
        });

        return result;
    }

    public ChunkedHighlightRows HighlightDocument(IReadOnlyList<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        int count = lines.Count;
        if (count == 0)
        {
            return ChunkedHighlightRows.Empty;
        }

        ChunkedHighlightRows result = ChunkedHighlightRows.Allocate(count);
        if (count < ParallelLineThreshold || Environment.ProcessorCount <= 1)
        {
            SpanSlabArena arena = new(Math.Min(1536, Math.Max(256, count * 3)));
            HighlightRange(lines, 0, count, SyntaxLineState.Initial, result, arena);
            return result;
        }

        int workers = Math.Clamp(Environment.ProcessorCount / 2, 2, 8);
        int chunkSize = Math.Max(256, (count + workers - 1) / workers);
        int chunkCount = (count + chunkSize - 1) / chunkSize;
        int[] chunkStarts = new int[chunkCount + 1];
        SyntaxLineState[] chunkStates = new SyntaxLineState[chunkCount];

        int actualChunks = BuildChunkBoundaries(lines, chunkSize, chunkStarts, chunkStates);

        Parallel.For(0, actualChunks, chunkIdx =>
        {
            int start = chunkStarts[chunkIdx];
            int end = chunkStarts[chunkIdx + 1];
            SpanSlabArena arena = new(Math.Min(1536, Math.Max(256, (end - start) * 3)));
            HighlightRange(lines, start, end, chunkStates[chunkIdx], result, arena);
        });

        return result;
    }

    /// <summary>
    /// Incrementally produces a new immutable <see cref="ChunkedHighlightRows"/> after an edit to
    /// [<paramref name="startLine"/> .. <paramref name="startLine"/> + <paramref name="oldLineCount"/>), re-highlighting
    /// only the edited range (plus preceding table header if needed) and cascading only while lexical state differs.
    /// </summary>
    public ChunkedHighlightRows ApplyLineEdit(
        IReadOnlyList<string> updatedLines,
        ChunkedHighlightRows previous,
        int startLine,
        int oldLineCount,
        int newLineCount)
    {
        int newTotal = updatedLines.Count;
        if (newTotal == 0)
        {
            return ChunkedHighlightRows.Empty;
        }

        int clampedStart = Math.Clamp(startLine, 0, Math.Max(0, newTotal - 1));
        int delta = newLineCount - oldLineCount;

        ChunkedHighlightRows.MutableFork fork = delta == 0 && previous.Count == newTotal
            ? previous.ForkSameLength()
            : previous.ForkResized(clampedStart, oldLineCount, newLineCount, newTotal);

        // Include previous line in case editing a delimiter row changed the preceding line's table-header styling.
        int dirtyStart = Math.Max(0, clampedStart - 1);
        int minEnd = Math.Min(newTotal, clampedStart + Math.Max(1, newLineCount));
        SyntaxLineState state = dirtyStart > 0 ? fork.GetState(dirtyStart - 1) : SyntaxLineState.Initial;
        SpanSlabArena arena = new(initialSlabSize: 64, maxSlabSize: 1024);

        int i = dirtyStart;
        while (i < newTotal)
        {
            SyntaxLineState prevEndState = fork.GetState(i);
            EditorLineContext context = BuildLineContext(updatedLines, i, state);
            HighlightedLine hl = HighlightLine(updatedLines[i].AsMemory(), state, arena, context);
            fork.Set(i, new StyledTextRow { Spans = hl.Spans }, hl.NextState);
            state = hl.NextState;
            i++;

            if (i >= minEnd && state == prevEndState)
            {
                break;
            }
        }

        return fork.Freeze();
    }

    public HighlightedLine HighlightLine(
        ReadOnlyMemory<char> lineMem,
        SyntaxLineState state,
        SpanSlabArena arena,
        EditorLineContext? context = null)
    {
        ReadOnlySpan<char> line = lineMem.Span;
        if (state.InCodeFence)
        {
            if (GfmTableSyntax.IsFenceClose(line, state.FenceMarker, state.FenceLength))
            {
                return new HighlightedLine
                {
                    Spans = arena.Single(new StyledSpan(lineMem, MarkdownStyles.Fence)),
                    NextState = state.ExitCodeFence(),
                };
            }

            return _syntaxHighlighter.HighlightLine(lineMem, state.FenceLanguage, state, arena);
        }

        if (GfmTableSyntax.TryMatchFenceOpen(line, out char marker, out int length))
        {
            ReadOnlySpan<char> trimmed = line.TrimStart();
            ReadOnlySpan<char> info = trimmed[length..].Trim();
            SyntaxLanguage language = SyntaxLanguage.Parse(info);
            return new HighlightedLine
            {
                Spans = _blockHighlighter.HighlightFenceOpen(lineMem, length, arena),
                NextState = state.EnterCodeFence(marker, length, language),
            };
        }

        EditorLineContext effective = context ?? EditorLineContext.None;
        ReadOnlyMemory<StyledSpan> spans = effective.IsTableDelimiter
            ? _blockHighlighter.HighlightTableDelimiterRow(lineMem, arena)
            : effective.IsTableHeader
                ? _blockHighlighter.HighlightTableHeaderRow(lineMem, arena)
                : _blockHighlighter.HighlightMarkdownLine(lineMem, arena);

        return new HighlightedLine
        {
            Spans = spans,
            NextState = state,
        };
    }

    private void HighlightRangeFromText(
        ReadOnlyMemory<char> sourceMem,
        List<Parsing.MarkdownBlockScanner.LineInfo> bounds,
        int start,
        int end,
        SyntaxLineState state,
        ChunkedHighlightRows result,
        SpanSlabArena arena)
    {
        ReadOnlySpan<char> src = sourceMem.Span;
        int total = bounds.Count;
        for (int i = start; i < end; i++)
        {
            Parsing.MarkdownBlockScanner.LineInfo ln = bounds[i];
            ReadOnlyMemory<char> lineMem = ln.Length > 0 ? sourceMem.Slice(ln.Start, ln.Length) : ReadOnlyMemory<char>.Empty;
            EditorLineContext context = BuildLineContextFromText(src, bounds, total, i, state);
            HighlightedLine highlighted = HighlightLine(lineMem, state, arena, context);
            state = highlighted.NextState;
            result.SetUnshared(i, new StyledTextRow { Spans = highlighted.Spans }, state);
        }
    }

    private void HighlightRange(
        IReadOnlyList<string> lines,
        int start,
        int end,
        SyntaxLineState state,
        ChunkedHighlightRows result,
        SpanSlabArena arena)
    {
        for (int i = start; i < end; i++)
        {
            string lineStr = lines[i];
            EditorLineContext context = BuildLineContext(lines, i, state);
            HighlightedLine highlighted = HighlightLine(lineStr.AsMemory(), state, arena, context);
            state = highlighted.NextState;
            result.SetUnshared(i, new StyledTextRow { Spans = highlighted.Spans }, state);
        }
    }

    private static int BuildChunkBoundariesFromText(
        ReadOnlySpan<char> src,
        List<Parsing.MarkdownBlockScanner.LineInfo> bounds,
        int targetChunkSize,
        int[] chunkStarts,
        SyntaxLineState[] chunkStates)
    {
        int count = bounds.Count;
        int chunkIdx = 0;
        chunkStarts[0] = 0;
        chunkStates[0] = SyntaxLineState.Initial;
        int nextTarget = targetChunkSize;

        bool inFence = false;
        char fenceMarker = '\0';
        int fenceLength = 0;

        for (int i = 0; i < count; i++)
        {
            if (!inFence && i >= nextTarget && chunkIdx + 1 < chunkStates.Length)
            {
                chunkIdx++;
                chunkStarts[chunkIdx] = i;
                chunkStates[chunkIdx] = SyntaxLineState.Initial;
                nextTarget = i + targetChunkSize;
            }

            Parsing.MarkdownBlockScanner.LineInfo ln = bounds[i];
            if (ln.Length < 3)
            {
                continue;
            }

            ReadOnlySpan<char> line = src.Slice(ln.Start, ln.Length);
            if (inFence)
            {
                if (GfmTableSyntax.IsFenceClose(line, fenceMarker, fenceLength))
                {
                    inFence = false;
                }
            }
            else if (GfmTableSyntax.TryMatchFenceOpen(line, out char marker, out int length))
            {
                inFence = true;
                fenceMarker = marker;
                fenceLength = length;
            }
        }

        chunkStarts[chunkIdx + 1] = count;
        return chunkIdx + 1;
    }

    private static int BuildChunkBoundaries(
        IReadOnlyList<string> lines,
        int targetChunkSize,
        int[] chunkStarts,
        SyntaxLineState[] chunkStates)
    {
        int count = lines.Count;
        int chunkIdx = 0;
        chunkStarts[0] = 0;
        chunkStates[0] = SyntaxLineState.Initial;
        int nextTarget = targetChunkSize;

        bool inFence = false;
        char fenceMarker = '\0';
        int fenceLength = 0;

        for (int i = 0; i < count; i++)
        {
            if (!inFence && i >= nextTarget && chunkIdx + 1 < chunkStates.Length)
            {
                chunkIdx++;
                chunkStarts[chunkIdx] = i;
                chunkStates[chunkIdx] = SyntaxLineState.Initial;
                nextTarget = i + targetChunkSize;
            }

            string lineStr = lines[i];
            if (lineStr.Length < 3)
            {
                continue;
            }

            ReadOnlySpan<char> line = lineStr.AsSpan();
            if (inFence)
            {
                if (GfmTableSyntax.IsFenceClose(line, fenceMarker, fenceLength))
                {
                    inFence = false;
                }
            }
            else if (GfmTableSyntax.TryMatchFenceOpen(line, out char marker, out int length))
            {
                inFence = true;
                fenceMarker = marker;
                fenceLength = length;
            }
        }

        chunkStarts[chunkIdx + 1] = count;
        return chunkIdx + 1;
    }

    private static EditorLineContext BuildLineContextFromText(
        ReadOnlySpan<char> src,
        List<Parsing.MarkdownBlockScanner.LineInfo> bounds,
        int total,
        int index,
        SyntaxLineState state)
    {
        if (state.InCodeFence)
        {
            return EditorLineContext.None;
        }

        Parsing.MarkdownBlockScanner.LineInfo ln = bounds[index];
        ReadOnlySpan<char> line = src.Slice(ln.Start, ln.Length);
        if (!line.Contains('|'))
        {
            return EditorLineContext.None;
        }

        if (GfmTableSyntax.IsDelimiterRow(line))
        {
            return new EditorLineContext { IsTableHeader = false, IsTableDelimiter = true };
        }

        if (index + 1 < total)
        {
            Parsing.MarkdownBlockScanner.LineInfo nextLn = bounds[index + 1];
            ReadOnlySpan<char> nextLine = src.Slice(nextLn.Start, nextLn.Length);
            if (nextLine.Contains('|') && GfmTableSyntax.IsDelimiterRow(nextLine))
            {
                return new EditorLineContext { IsTableHeader = true, IsTableDelimiter = false };
            }
        }

        return EditorLineContext.None;
    }

    private static EditorLineContext BuildLineContext(IReadOnlyList<string> lines, int index, SyntaxLineState state)
    {
        if (state.InCodeFence)
        {
            return EditorLineContext.None;
        }

        ReadOnlySpan<char> line = lines[index].AsSpan();
        if (!line.Contains('|'))
        {
            return EditorLineContext.None;
        }

        if (GfmTableSyntax.IsDelimiterRow(line))
        {
            return new EditorLineContext { IsTableHeader = false, IsTableDelimiter = true };
        }

        if (index + 1 < lines.Count && lines[index + 1].Contains('|') && GfmTableSyntax.IsDelimiterRow(lines[index + 1].AsSpan()))
        {
            return new EditorLineContext { IsTableHeader = true, IsTableDelimiter = false };
        }

        return EditorLineContext.None;
    }
}
