namespace EscMark.Workbench.Abstractions.Views.Document;

/// <summary>
/// A validated half-open range of zero-based character columns [<see cref="StartColumn"/> .. <see cref="EndColumn"/>).
/// </summary>
public readonly record struct ColumnRange
{
    /// <summary>
    /// Initializes a validated half-open column range.
    /// </summary>
    /// <param name="startColumn">Zero-based inclusive start column.</param>
    /// <param name="endColumn">Zero-based exclusive end column.</param>
    public ColumnRange(int startColumn, int endColumn)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(startColumn);
        ArgumentOutOfRangeException.ThrowIfLessThan(endColumn, startColumn);
        StartColumn = startColumn;
        EndColumn = endColumn;
    }

    /// <summary>Zero-based inclusive starting column.</summary>
    public int StartColumn { get; }

    /// <summary>Zero-based exclusive ending column.</summary>
    public int EndColumn { get; }

    /// <summary>Number of columns covered by the range.</summary>
    public int Length => EndColumn - StartColumn;

    /// <summary>Gets whether the range covers zero columns.</summary>
    public bool IsEmpty => EndColumn <= StartColumn;

    /// <summary>Returns whether <paramref name="column"/> lies inside [<see cref="StartColumn"/> .. <see cref="EndColumn"/>).</summary>
    /// <param name="column">Zero-based column index to check.</param>
    public bool Contains(int column) => column >= StartColumn && column < EndColumn;
}
