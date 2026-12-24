using EscMark.Workbench.Abstractions.Views.Document;

namespace EscMark.Workbench.Documents;

/// <summary>
/// Caches starting UTF-16 character offsets for an observed <see cref="IReadOnlyTextBuffer"/>,
/// providing O(1) line-to-offset and O(log N) offset-to-position lookups.
/// </summary>
internal sealed class LineOffsetIndex
{
    private IReadOnlyTextBuffer? _buffer;
    private int[] _lineStartOffsets = [0];
    private int? _cachedVersion;
    private LineEnding _cachedLineEnding;

    /// <summary>Creates an index not yet bound to a buffer.</summary>
    public LineOffsetIndex()
    {
    }

    /// <summary>Creates an index observing <paramref name="buffer"/>.</summary>
    public LineOffsetIndex(IReadOnlyTextBuffer buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        _buffer = buffer;
    }

    /// <summary>Binds this index to a different buffer and invalidates cached offsets.</summary>
    public void Observe(IReadOnlyTextBuffer buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (!ReferenceEquals(_buffer, buffer))
        {
            _buffer = buffer;
            Invalidate();
        }
    }

    /// <summary>Computes the exact UTF-16 character offset of <paramref name="lineIndex"/> in O(1).</summary>
    public int GetLineStartOffset(int lineIndex)
    {
        IReadOnlyTextBuffer buffer = RequireBuffer();
        if (buffer.LineCount == 0)
        {
            return 0;
        }

        EnsureBuilt(buffer);
        int clamped = Math.Clamp(lineIndex, 0, buffer.LineCount - 1);
        return _lineStartOffsets[clamped];
    }

    /// <summary>Computes the exact UTF-16 character offset of <paramref name="position"/> in O(1).</summary>
    public int GetCharacterOffset(TextPosition position)
    {
        IReadOnlyTextBuffer buffer = RequireBuffer();
        if (buffer.LineCount == 0)
        {
            return 0;
        }

        EnsureBuilt(buffer);
        int line = Math.Clamp(position.Line, 0, buffer.LineCount - 1);
        int col = Math.Clamp(position.Column, 0, buffer.Lines[line].Length);
        return _lineStartOffsets[line] + col;
    }

    /// <summary>Maps a UTF-16 character offset back to a <see cref="TextPosition"/> in O(log N).</summary>
    public TextPosition GetPositionForOffset(int offset)
    {
        IReadOnlyTextBuffer buffer = RequireBuffer();
        if (offset <= 0 || buffer.LineCount == 0)
        {
            return TextPosition.Zero;
        }

        EnsureBuilt(buffer);
        int idx = Array.BinarySearch(_lineStartOffsets, 0, buffer.LineCount, offset);
        int line = idx >= 0 ? idx : Math.Clamp(~idx - 1, 0, buffer.LineCount - 1);
        int col = Math.Clamp(offset - _lineStartOffsets[line], 0, buffer.Lines[line].Length);
        return new TextPosition(line, col);
    }

    /// <summary>Invalidates cached line offsets so the next query rebuilds them.</summary>
    public void Invalidate() => _cachedVersion = null;

    private IReadOnlyTextBuffer RequireBuffer()
        => _buffer ?? throw new InvalidOperationException("LineOffsetIndex is not observing a text buffer.");

    private void EnsureBuilt(IReadOnlyTextBuffer buffer)
    {
        int lineCount = buffer.LineCount;
        if (_cachedVersion == buffer.Version
            && _cachedLineEnding == buffer.LineEnding
            && _lineStartOffsets.Length >= lineCount)
        {
            return;
        }

        if (_lineStartOffsets.Length < lineCount)
        {
            _lineStartOffsets = new int[Math.Max(lineCount, _lineStartOffsets.Length * 2)];
        }

        int newlineLen = buffer.LineEnding == LineEnding.CarriageReturnLineFeed ? 2 : 1;
        int offset = 0;
        IReadOnlyList<string> lines = buffer.Lines;
        for (int i = 0; i < lineCount; i++)
        {
            _lineStartOffsets[i] = offset;
            offset += lines[i].Length + newlineLen;
        }

        _cachedVersion = buffer.Version;
        _cachedLineEnding = buffer.LineEnding;
    }
}
