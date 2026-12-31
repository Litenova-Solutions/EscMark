using EscMark.Markdown.Abstractions.Parsing.Extensions;

namespace EscMark.Markdown.Abstractions.Parsing;

/// <summary>
/// A single cell inside a parsed Markdown table row.
/// </summary>
public readonly struct TableCell
{
    private readonly IReadOnlyList<InlineImageEntry>? _inlineImages;
    private readonly int _colSpan;

    /// <summary>
    /// Shared empty table cell value.
    /// </summary>
    public static TableCell Empty => default;

    /// <summary>
    /// Ordered styled spans forming the cell content.
    /// </summary>
    public ReadOnlyMemory<StyledSpan> Spans { get; init; }

    /// <summary>
    /// Metadata entries for inline images or linked badges contained inside this cell.
    /// </summary>
    public IReadOnlyList<InlineImageEntry> InlineImages
    {
        get => _inlineImages ?? [];
        init => _inlineImages = value;
    }

    /// <summary>
    /// Number of logical columns spanned by this cell (minimum 1).
    /// </summary>
    public int ColSpan
    {
        get => _colSpan <= 0 ? 1 : _colSpan;
        init => _colSpan = value;
    }
}
