using EscMark.Html.Abstractions.Nodes;

namespace EscMark.Html.Abstractions.Scanning;

/// <summary>
/// Result of scanning an inline HTML tag or comment starting at a <c>&lt;</c> character.
/// </summary>
/// <param name="Kind">Classification of the matched inline HTML construct.</param>
/// <param name="TagKind">Known HTML tag classification when applicable.</param>
/// <param name="InnerStart">Start index of the inner content for <see cref="HtmlInlineMatchKind.PairedTag"/>, or tag start otherwise.</param>
/// <param name="InnerLength">Length of the inner content for <see cref="HtmlInlineMatchKind.PairedTag"/>, or 0 otherwise.</param>
/// <param name="NextPosition">Character index immediately after the matched construct.</param>
/// <param name="Href">Trimmed <c>href</c> attribute value when matching an anchor (<c>&lt;a&gt;</c>) tag, or <see langword="null"/>.</param>
/// <param name="Image">Parsed image data when <see cref="Kind"/> is <see cref="HtmlInlineMatchKind.InlineImage"/>, or <see langword="null"/>.</param>
public readonly record struct HtmlInlineMatch(
    HtmlInlineMatchKind Kind,
    HtmlTagKind TagKind,
    int InnerStart,
    int InnerLength,
    int NextPosition,
    string? Href,
    HtmlInlineImageData? Image = null);
