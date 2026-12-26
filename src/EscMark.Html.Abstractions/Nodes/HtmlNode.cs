namespace EscMark.Html.Abstractions.Nodes;

/// <summary>
/// Immutable closed union representing a parsed HTML node with relative source coordinates.
/// </summary>
public abstract class HtmlNode
{
    /// <summary>
    /// Initializes a parsed HTML node.
    /// </summary>
    protected HtmlNode()
    {
    }

    /// <summary>
    /// Zero-based UTF-16 character offset relative to the start of the parsed fragment.
    /// </summary>
    public required int SourceOffset { get; init; }

    /// <summary>
    /// Length in UTF-16 characters of this node in the source fragment.
    /// </summary>
    public required int SourceLength { get; init; }

    /// <summary>
    /// Zero-based newline count from the start of the parsed fragment to where this node begins.
    /// </summary>
    public required int SourceLineOffset { get; init; }

    /// <summary>
    /// An HTML element with tag identity, parsed attributes, and child nodes.
    /// </summary>
    public sealed class Element : HtmlNode
    {
        /// <summary>
        /// Original element tag name as written in the HTML source.
        /// </summary>
        public required string TagName { get; init; }

        /// <summary>
        /// Known HTML5 tag classification, or <see cref="HtmlTagKind.Unknown"/> for unrecognized tags.
        /// </summary>
        public required HtmlTagKind TagKind { get; init; }

        /// <summary>
        /// Ordered list of parsed element attributes with decoded values.
        /// </summary>
        public required IReadOnlyList<HtmlAttribute> Attributes { get; init; }

        /// <summary>
        /// Ordered list of child nodes inside this element.
        /// </summary>
        public required IReadOnlyList<HtmlNode> Children { get; init; }

        /// <summary>
        /// Whether this element was void or explicitly self-closed.
        /// </summary>
        public bool IsSelfClosing { get; init; }
    }

    /// <summary>
    /// A literal text run inside an HTML fragment.
    /// </summary>
    public sealed class Text : HtmlNode
    {
        /// <summary>
        /// Raw character slice from the source fragment (prior to whitespace normalization or entity decoding).
        /// </summary>
        public required ReadOnlyMemory<char> RawText { get; init; }
    }

    /// <summary>
    /// An HTML comment (<c>&lt;!-- ... --&gt;</c>) preserved when <see cref="HtmlParseOptions.PreserveComments"/> is enabled.
    /// </summary>
    public sealed class Comment : HtmlNode
    {
        /// <summary>
        /// Raw inner comment slice excluding the opening and closing delimiters.
        /// </summary>
        public required ReadOnlyMemory<char> Content { get; init; }
    }
}
