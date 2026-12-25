using System.Runtime.CompilerServices;
using EscMark.Markdown.Abstractions.Parsing;

namespace EscMark.Markdown.Abstractions.Syntax;

/// <summary>
/// Result of syntax-highlighting all logical lines of a Markdown document.
/// </summary>
public sealed class DocumentHighlight
{
    /// <summary>
    /// Shared empty document highlight with no styled rows.
    /// </summary>
    public static DocumentHighlight Empty { get; } = new()
    {
        Lines = [],
        LineMemory = ReadOnlyMemory<StyledTextRow>.Empty,
    };

    /// <summary>
    /// Styled rows indexed by zero-based logical line number.
    /// </summary>
    public required IReadOnlyList<StyledTextRow> Lines { get; init; }

    /// <summary>
    /// Contiguous memory slice over <see cref="Lines"/> for zero-overhead span indexing.
    /// </summary>
    public ReadOnlyMemory<StyledTextRow> LineMemory { get; init; }

    /// <summary>
    /// Returns the styled spans for <paramref name="lineIndex"/>, or empty memory if out of bounds.
    /// </summary>
    /// <param name="lineIndex">Zero-based logical line index.</param>
    /// <returns>The styled spans for the line, or empty memory when out of bounds.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ReadOnlyMemory<StyledSpan> GetLineSpans(int lineIndex)
    {
        ReadOnlySpan<StyledTextRow> rows = LineMemory.Span;
        if ((uint)lineIndex < (uint)rows.Length)
        {
            return rows[lineIndex].Spans;
        }

        return (uint)lineIndex < (uint)Lines.Count ? Lines[lineIndex].Spans : ReadOnlyMemory<StyledSpan>.Empty;
    }
}
