using System.Runtime.CompilerServices;
using EscMark.Markdown.Abstractions.Parsing;

namespace EscMark.Markdown.Styling;

/// <summary>
/// Bump-allocating slab arena for <see cref="StyledSpan"/> slices that eliminates per-line list and array allocations.
/// </summary>
internal sealed class SpanSlabArena
{
    private const int DefaultInitialSlabSize = 256;
    private const int DefaultMaxSlabSize = 1536;

    private readonly int _maxSlabSize;
    private StyledSpan[] _current;
    private int _offset;
    private int _nextSlabSize;

    public SpanSlabArena(int initialSlabSize = DefaultInitialSlabSize, int maxSlabSize = DefaultMaxSlabSize)
    {
        int initial = Math.Max(16, initialSlabSize);
        _maxSlabSize = Math.Max(initial, maxSlabSize);
        _current = new StyledSpan[initial];
        _nextSlabSize = Math.Min(_maxSlabSize, initial * 2);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int Begin() => _offset;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int CountSince(int mark) => _offset - mark;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Add(in StyledSpan span, ref int mark)
    {
        if ((uint)_offset >= (uint)_current.Length)
        {
            GrowForInProgress(1, ref mark);
        }

        _current[_offset++] = span;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AddRange(ReadOnlySpan<StyledSpan> spans, ref int mark)
    {
        if (spans.IsEmpty)
        {
            return;
        }

        if (_offset + spans.Length > _current.Length)
        {
            GrowForInProgress(spans.Length, ref mark);
        }

        spans.CopyTo(_current.AsSpan(_offset, spans.Length));
        _offset += spans.Length;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ReadOnlyMemory<StyledSpan> Commit(int mark)
    {
        int count = _offset - mark;
        return count <= 0 ? ReadOnlyMemory<StyledSpan>.Empty : new ReadOnlyMemory<StyledSpan>(_current, mark, count);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ReadOnlyMemory<StyledSpan> Single(in StyledSpan span)
    {
        if ((uint)_offset >= (uint)_current.Length)
        {
            AllocateFreshSlab(1);
        }

        int pos = _offset++;
        _current[pos] = span;
        return new ReadOnlyMemory<StyledSpan>(_current, pos, 1);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ReadOnlyMemory<StyledSpan> Copy(ReadOnlySpan<StyledSpan> spans)
    {
        if (spans.IsEmpty)
        {
            return ReadOnlyMemory<StyledSpan>.Empty;
        }

        if (_offset + spans.Length > _current.Length)
        {
            AllocateFreshSlab(spans.Length);
        }

        int start = _offset;
        spans.CopyTo(_current.AsSpan(start, spans.Length));
        _offset += spans.Length;
        return new ReadOnlyMemory<StyledSpan>(_current, start, spans.Length);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void GrowForInProgress(int additional, ref int mark)
    {
        int inProgress = _offset - mark;
        int required = inProgress + additional;
        int nextSize = Math.Max(_nextSlabSize, required * 2);
        StyledSpan[] nextSlab = new StyledSpan[nextSize];

        if (inProgress > 0)
        {
            _current.AsSpan(mark, inProgress).CopyTo(nextSlab);
        }

        _current = nextSlab;
        _offset = inProgress;
        mark = 0;
        _nextSlabSize = Math.Min(_maxSlabSize, Math.Max(_nextSlabSize * 2, nextSize));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void AllocateFreshSlab(int required)
    {
        int nextSize = Math.Max(_nextSlabSize, required);
        _current = new StyledSpan[nextSize];
        _offset = 0;
        _nextSlabSize = Math.Min(_maxSlabSize, Math.Max(_nextSlabSize * 2, nextSize));
    }
}
