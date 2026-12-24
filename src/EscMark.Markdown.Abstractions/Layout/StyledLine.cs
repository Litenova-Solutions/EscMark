using EscMark.Markdown.Abstractions.Parsing;

namespace EscMark.Markdown.Abstractions.Layout;

/// <summary>
/// A single wrapped visual line in a laid-out Markdown document.
/// </summary>
public sealed class StyledLine
{
    /// <summary>
    /// Shared empty visual line instance.
    /// </summary>
    public static StyledLine Empty { get; } = new()
    {
        Spans = [],
    };

    /// <summary>
    /// Ordered styled spans arranged left to right.
    /// </summary>
    public required IReadOnlyList<StyledSpan> Spans { get; init; }

    /// <summary>
    /// Zero-based UTF-16 character offset in the Markdown source where this line originates, or <see langword="null"/> if synthetic.
    /// </summary>
    public int? SourceOffset { get; init; }

    /// <summary>
    /// Markdown heading level (1 to 6), or 0 for non-heading lines.
    /// </summary>
    public byte HeadingLevel { get; init; }

    /// <summary>
    /// One-based Markdown source line number for this line, or <see langword="null"/> for continuation or synthetic lines.
    /// </summary>
    public int? SourceLineNumber { get; init; }

    /// <summary>
    /// Gets whether a divider rule should follow this line (for top-level headings).
    /// </summary>
    public bool HasBottomRule { get; init; }

    /// <summary>
    /// Typed code block identifier when this line belongs to a framed code block, or <see langword="null"/> otherwise.
    /// </summary>
    public CodeBlockId? CodeBlockId { get; init; }

    /// <summary>
    /// Typed image identifier on the anchor line emitted for a standalone image region, or <see langword="null"/> otherwise.
    /// </summary>
    public ImageId? ImageId { get; init; }

    /// <summary>
    /// Gets whether this line is the non-selectable top or bottom frame row of a code block.
    /// </summary>
    public bool IsCodeFrameLine { get; init; }

    /// <summary>
    /// Gets the total UTF-16 character count across all spans on this line without allocating.
    /// </summary>
    public int PlainTextLength
    {
        get
        {
            int total = 0;
            for (int i = 0; i < Spans.Count; i++)
            {
                total += Spans[i].Text.Length;
            }

            return total;
        }
    }

    /// <summary>
    /// Concatenates the plain text of all spans on this line into a single string.
    /// </summary>
    /// <returns>The concatenated plain text.</returns>
    public string ExtractPlainText()
    {
        if (Spans.Count == 0)
        {
            return string.Empty;
        }

        if (Spans.Count == 1)
        {
            return Spans[0].Text;
        }

        return string.Create(PlainTextLength, Spans, static (dest, spans) =>
        {
            int pos = 0;
            for (int i = 0; i < spans.Count; i++)
            {
                ReadOnlySpan<char> text = spans[i].Text.AsSpan();
                text.CopyTo(dest[pos..]);
                pos += text.Length;
            }
        });
    }
}
