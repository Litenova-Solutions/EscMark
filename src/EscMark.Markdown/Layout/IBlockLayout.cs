using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Parsing;

namespace EscMark.Markdown.Layout;

/// <summary>
/// Strategy interface for laying out a specific <see cref="MarkdownBlock"/> subtype into wrapped visual lines.
/// </summary>
internal interface IBlockLayout
{
    void LayoutBlock(MarkdownBlock block, LayoutContext context, List<StyledLine> output);
}
