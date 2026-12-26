namespace EscMark.Html.Abstractions;

/// <summary>
/// Configuration controlling how <see cref="IHtmlParser"/> constructs an <see cref="Nodes.HtmlFragment"/>.
/// </summary>
public sealed class HtmlParseOptions
{
    /// <summary>
    /// Gets the default parse options (strips ignored non-visual elements and omits comments).
    /// </summary>
    public static HtmlParseOptions Default { get; } = new();

    /// <summary>
    /// Gets a value indicating whether non-visual elements (<c>script</c>, <c>style</c>, <c>noscript</c>) are omitted from the tree.
    /// </summary>
    public bool StripIgnoredElements { get; init; } = true;

    /// <summary>
    /// Gets a value indicating whether HTML comments (<c>&lt;!-- ... --&gt;</c>) are preserved as <see cref="Nodes.HtmlNode.Comment"/> nodes.
    /// </summary>
    public bool PreserveComments { get; init; }
}
