namespace EscMark.Workbench.Abstractions.Views.Document;

/// <summary>
/// A zero-based line and column coordinate inside a text buffer or rendered document.
/// </summary>
/// <param name="Line">Zero-based line index.</param>
/// <param name="Column">Zero-based character column index.</param>
public readonly record struct TextPosition(int Line, int Column) : IComparable<TextPosition>
{
    /// <summary>Origin coordinate (line 0, column 0).</summary>
    public static TextPosition Zero => new(0, 0);

    /// <inheritdoc/>
    public int CompareTo(TextPosition other)
    {
        int lineCmp = Line.CompareTo(other.Line);
        return lineCmp != 0 ? lineCmp : Column.CompareTo(other.Column);
    }

    /// <summary>Returns <see langword="true"/> when <paramref name="left"/> precedes <paramref name="right"/>.</summary>
    public static bool operator <(TextPosition left, TextPosition right) => left.CompareTo(right) < 0;

    /// <summary>Returns <see langword="true"/> when <paramref name="left"/> follows <paramref name="right"/>.</summary>
    public static bool operator >(TextPosition left, TextPosition right) => left.CompareTo(right) > 0;

    /// <summary>Returns <see langword="true"/> when <paramref name="left"/> precedes or equals <paramref name="right"/>.</summary>
    public static bool operator <=(TextPosition left, TextPosition right) => left.CompareTo(right) <= 0;

    /// <summary>Returns <see langword="true"/> when <paramref name="left"/> follows or equals <paramref name="right"/>.</summary>
    public static bool operator >=(TextPosition left, TextPosition right) => left.CompareTo(right) >= 0;
}
