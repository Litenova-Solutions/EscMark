namespace EscMark.Markdown.Abstractions.Parsing;

/// <summary>
/// Represents a contiguous UTF-16 character range in the raw Markdown source.
/// </summary>
/// <param name="Start">Zero-based UTF-16 starting character offset.</param>
/// <param name="Length">Length of the range in UTF-16 characters.</param>
public readonly record struct SourceRange(int Start, int Length)
{
    /// <summary>
    /// Exclusive end offset of the range in UTF-16 characters.
    /// </summary>
    public int End => Start + Length;

    /// <summary>
    /// Gets whether the range contains no characters.
    /// </summary>
    public bool IsEmpty => Length <= 0;

    /// <summary>
    /// Returns whether <paramref name="offset"/> falls inside [<see cref="Start"/> .. <see cref="End"/>).
    /// </summary>
    /// <param name="offset">Zero-based UTF-16 offset to test.</param>
    /// <returns><see langword="true"/> when <paramref name="offset"/> is within the half-open range.</returns>
    public bool Contains(int offset) => offset >= Start && offset < End;

    /// <summary>
    /// Returns the slice of <paramref name="source"/> represented by this range, clamped to the span bounds.
    /// </summary>
    /// <param name="source">Source character span to slice.</param>
    /// <returns>The sliced character span, or an empty span when the range is empty or out of bounds.</returns>
    public ReadOnlySpan<char> Slice(ReadOnlySpan<char> source)
    {
        if (Length <= 0 || Start < 0 || Start >= source.Length)
        {
            return [];
        }

        int clampedLength = Math.Min(Length, source.Length - Start);
        return source.Slice(Start, clampedLength);
    }
}
