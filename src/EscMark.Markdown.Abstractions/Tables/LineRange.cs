namespace EscMark.Markdown.Abstractions.Tables;

/// <summary>
/// A validated half-open range of zero-based logical line indices [<see cref="StartLine"/> .. <see cref="EndLine"/>).
/// </summary>
public readonly record struct LineRange
{
    /// <summary>
    /// Initializes a validated half-open line range.
    /// </summary>
    /// <param name="startLine">Zero-based inclusive start line index.</param>
    /// <param name="endLine">Zero-based exclusive end line index.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="startLine"/> is negative or less than <paramref name="endLine"/> is violated.</exception>
    public LineRange(int startLine, int endLine)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(startLine);
        ArgumentOutOfRangeException.ThrowIfLessThan(endLine, startLine);
        StartLine = startLine;
        EndLine = endLine;
    }

    /// <summary>
    /// Zero-based inclusive starting line index.
    /// </summary>
    public int StartLine { get; }

    /// <summary>
    /// Zero-based exclusive ending line index.
    /// </summary>
    public int EndLine { get; }

    /// <summary>
    /// Number of lines covered by the range.
    /// </summary>
    public int LineCount => EndLine - StartLine;

    /// <summary>
    /// Gets whether the range covers zero lines.
    /// </summary>
    public bool IsEmpty => EndLine <= StartLine;

    /// <summary>
    /// Returns whether <paramref name="line"/> lies within [<see cref="StartLine"/> .. <see cref="EndLine"/>).
    /// </summary>
    /// <param name="line">Zero-based logical line index to check.</param>
    /// <returns><see langword="true"/> when <paramref name="line"/> is inside the range.</returns>
    public bool Contains(int line) => line >= StartLine && line < EndLine;
}
