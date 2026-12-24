namespace EscMark.Markdown.Abstractions.Layout;

/// <summary>
/// Options controlling how <see cref="IMarkdownDocument.CreateLayout"/> wraps Markdown blocks into visual lines.
/// </summary>
public sealed class DocumentLayoutOptions
{
    /// <summary>
    /// Target viewport width in character columns.
    /// </summary>
    public required int MaxColumns { get; init; }

    /// <summary>
    /// Gets whether heading wrap widths account for enlarged heading glyphs.
    /// </summary>
    public bool UseScaledHeadings { get; init; } = true;
}
