namespace EscMark.Markdown.Abstractions.Parsing.Extensions;

/// <summary>
/// Horizontal alignment for blocks, headings, images, and paragraphs.
/// </summary>
public enum TextAlignment : byte
{
    /// <summary>Aligned to the leading (left) edge.</summary>
    Left = 0,

    /// <summary>Horizontally centered within the available content width.</summary>
    Center = 1,

    /// <summary>Aligned to the trailing (right) edge.</summary>
    Right = 2,
}
