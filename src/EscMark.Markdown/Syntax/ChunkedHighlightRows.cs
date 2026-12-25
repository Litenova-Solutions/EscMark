using System.Collections;
using System.Runtime.CompilerServices;
using EscMark.Markdown.Abstractions.Parsing;

namespace EscMark.Markdown.Syntax;

/// <summary>
/// Two-level SOH-allocated persistent table of highlighted editor rows and lexical end states.
/// Keeps every backing chunk under 4 KB so large documents avoid LOH allocations and single-line edits
/// preserve full snapshot immutability via O(1) copy-on-write chunk cloning.
/// </summary>
internal sealed class ChunkedHighlightRows : IReadOnlyList<StyledTextRow>
{
    internal const int ChunkShift = 8;
    internal const int ChunkSize = 1 << ChunkShift;
    internal const int ChunkMask = ChunkSize - 1;

    private readonly StyledTextRow[][] _rowChunks;
    private readonly SyntaxLineState[][] _stateChunks;
    private readonly int _count;

    /// <summary>Shared empty highlight table.</summary>
    public static ChunkedHighlightRows Empty { get; } = new([], [], 0);

    private ChunkedHighlightRows(StyledTextRow[][] rowChunks, SyntaxLineState[][] stateChunks, int count)
    {
        _rowChunks = rowChunks;
        _stateChunks = stateChunks;
        _count = count;
    }

    /// <inheritdoc />
    public int Count => _count;

    /// <inheritdoc />
    public StyledTextRow this[int index]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _rowChunks[index >> ChunkShift][index & ChunkMask];
    }

    /// <summary>Allocates a fresh table with <paramref name="count"/> slots backed by SOH chunks.</summary>
    public static ChunkedHighlightRows Allocate(int count)
    {
        if (count <= 0)
        {
            return Empty;
        }

        int chunkCount = (count + ChunkMask) >> ChunkShift;
        StyledTextRow[][] rowChunks = new StyledTextRow[chunkCount][];
        SyntaxLineState[][] stateChunks = new SyntaxLineState[chunkCount][];
        for (int c = 0; c < chunkCount; c++)
        {
            int len = c == chunkCount - 1 ? count - (c << ChunkShift) : ChunkSize;
            rowChunks[c] = new StyledTextRow[len];
            stateChunks[c] = new SyntaxLineState[len];
        }

        return new ChunkedHighlightRows(rowChunks, stateChunks, count);
    }

    /// <summary>Gets the lexical end state after logical line <paramref name="index"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public SyntaxLineState GetState(int index)
        => _stateChunks[index >> ChunkShift][index & ChunkMask];

    /// <summary>Writes the row and lexical end state at <paramref name="index"/> during initial population.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void SetUnshared(int index, StyledTextRow row, SyntaxLineState state)
    {
        int chunk = index >> ChunkShift;
        int offset = index & ChunkMask;
        _rowChunks[chunk][offset] = row;
        _stateChunks[chunk][offset] = state;
    }

    /// <summary>
    /// Creates an editable copy-on-write fork for a line-count-preserving edit without mutating the source snapshot.
    /// </summary>
    internal MutableFork ForkSameLength()
    {
        StyledTextRow[][] nextRows = (StyledTextRow[][])_rowChunks.Clone();
        SyntaxLineState[][] nextStates = (SyntaxLineState[][])_stateChunks.Clone();
        return new MutableFork(nextRows, nextStates, _rowChunks, _count);
    }

    /// <summary>
    /// Creates an immutable-source fork for a line-count-changing edit, sharing untouched leading chunks by reference.
    /// </summary>
    internal MutableFork ForkResized(int clampedStart, int oldLineCount, int newLineCount, int newTotal)
    {
        int newChunkCount = (newTotal + ChunkMask) >> ChunkShift;
        StyledTextRow[][] nextRows = new StyledTextRow[newChunkCount][];
        SyntaxLineState[][] nextStates = new SyntaxLineState[newChunkCount][];

        int prefixCount = Math.Min(clampedStart, Math.Min(_count, newTotal));
        int sharedChunks = Math.Min(prefixCount >> ChunkShift, Math.Min(_rowChunks.Length, newChunkCount));
        for (int c = 0; c < sharedChunks; c++)
        {
            if (_rowChunks[c].Length == ChunkSize && (c < newChunkCount - 1 || newTotal - (c << ChunkShift) == ChunkSize))
            {
                nextRows[c] = _rowChunks[c];
                nextStates[c] = _stateChunks[c];
            }
            else
            {
                sharedChunks = c;
                break;
            }
        }

        for (int c = sharedChunks; c < newChunkCount; c++)
        {
            int len = c == newChunkCount - 1 ? newTotal - (c << ChunkShift) : ChunkSize;
            nextRows[c] = new StyledTextRow[len];
            nextStates[c] = new SyntaxLineState[len];
        }

        // Copy remaining partial prefix after shared whole chunks.
        int prefixOffset = sharedChunks << ChunkShift;
        if (prefixOffset < prefixCount)
        {
            CopyRange(this, prefixOffset, nextRows, nextStates, prefixOffset, prefixCount - prefixOffset);
        }

        // Copy shifted suffix after the edited range.
        int oldSuffixStart = clampedStart + oldLineCount;
        int newSuffixStart = clampedStart + newLineCount;
        int suffixCount = Math.Min(_count - oldSuffixStart, newTotal - newSuffixStart);
        if (suffixCount > 0 && oldSuffixStart >= 0 && newSuffixStart >= 0)
        {
            CopyRange(this, oldSuffixStart, nextRows, nextStates, newSuffixStart, suffixCount);
        }

        return new MutableFork(nextRows, nextStates, _rowChunks, newTotal);
    }

    private static void CopyRange(
        ChunkedHighlightRows src,
        int srcIndex,
        StyledTextRow[][] dstRows,
        SyntaxLineState[][] dstStates,
        int dstIndex,
        int length)
    {
        while (length > 0)
        {
            int sChunk = srcIndex >> ChunkShift;
            int sOff = srcIndex & ChunkMask;
            int dChunk = dstIndex >> ChunkShift;
            int dOff = dstIndex & ChunkMask;

            int sAvail = src._rowChunks[sChunk].Length - sOff;
            int dAvail = dstRows[dChunk].Length - dOff;
            int step = Math.Min(length, Math.Min(sAvail, dAvail));

            Array.Copy(src._rowChunks[sChunk], sOff, dstRows[dChunk], dOff, step);
            Array.Copy(src._stateChunks[sChunk], sOff, dstStates[dChunk], dOff, step);

            srcIndex += step;
            dstIndex += step;
            length -= step;
        }
    }

    /// <inheritdoc />
    public IEnumerator<StyledTextRow> GetEnumerator()
    {
        for (int c = 0; c < _rowChunks.Length; c++)
        {
            StyledTextRow[] chunk = _rowChunks[c];
            for (int i = 0; i < chunk.Length; i++)
            {
                yield return chunk[i];
            }
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    internal struct MutableFork
    {
        private readonly StyledTextRow[][] _rows;
        private readonly SyntaxLineState[][] _states;
        private readonly StyledTextRow[][] _originalRows;
        private readonly int _count;

        public MutableFork(
            StyledTextRow[][] rows,
            SyntaxLineState[][] states,
            StyledTextRow[][] originalRows,
            int count)
        {
            _rows = rows;
            _states = states;
            _originalRows = originalRows;
            _count = count;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public SyntaxLineState GetState(int index)
            => _states[index >> ChunkShift][index & ChunkMask];

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(int index, StyledTextRow row, SyntaxLineState state)
        {
            int chunk = index >> ChunkShift;
            if (chunk < _originalRows.Length && ReferenceEquals(_rows[chunk], _originalRows[chunk]))
            {
                _rows[chunk] = (StyledTextRow[])_rows[chunk].Clone();
                _states[chunk] = (SyntaxLineState[])_states[chunk].Clone();
            }

            int offset = index & ChunkMask;
            _rows[chunk][offset] = row;
            _states[chunk][offset] = state;
        }

        public ChunkedHighlightRows Freeze() => new(_rows, _states, _count);
    }
}
