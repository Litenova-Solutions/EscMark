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
    };

    /// <summary>
    /// Styled rows indexed by zero-based logical line number.
    /// </summary>
    public required IReadOnlyList<StyledTextRow> Lines { get; init; }

    /// <summary>
    /// Returns the styled spans for <paramref name="lineIndex"/>, or an empty collection if out of bounds.
    /// </summary>
    /// <param name="lineIndex">Zero-based logical line index.</param>
    /// <returns>The styled spans for the line, or an empty list when out of bounds.</returns>
    public IReadOnlyList<StyledSpan> GetLineSpans(int lineIndex)
    {
        if ((uint)lineIndex >= (uint)Lines.Count)
        {
            return [];
        }

        return Lines[lineIndex].Spans;
    }
}
