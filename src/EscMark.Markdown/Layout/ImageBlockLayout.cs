using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Parsing;

namespace EscMark.Markdown.Layout;

/// <summary>
/// Lays out <see cref="MarkdownBlock.Image"/> blocks as a single anchor line and records an <see cref="ImageRegion"/>.
/// </summary>
internal sealed class ImageBlockLayout : IBlockLayout
{
    public void LayoutBlock(MarkdownBlock block, LayoutContext context, List<StyledLine> output)
    {
        if (block is not MarkdownBlock.Image image)
        {
            return;
        }

        ImageId id = new(context.Images.Count);
        int visualLineIndex = output.Count;
        int bqCols = image.BlockquoteDepth * LayoutContext.BlockquoteIndentColumns;
        List<StyledSpan> bqOnlySpans = [];
        if (image.BlockquoteDepth > 0)
        {
            context.AppendBlockquoteBars(bqOnlySpans, image.BlockquoteDepth);
        }

        output.Add(new StyledLine
        {
            Spans = bqOnlySpans,
            SourceOffset = image.SourceOffset,
            HeadingLevel = 0,
            SourceLineNumber = image.SourceLine,
            ImageId = id,
        });

        context.Images.Add(new ImageRegion
        {
            Id = id,
            Source = image.Source,
            AltText = image.AltText,
            LinkTarget = image.LinkTarget,
            VisualLineIndex = visualLineIndex,
            SourceLineNumber = image.SourceLine,
            BlockquoteColumns = bqCols,
            SourceOffset = image.SourceOffset,
        });
    }
}
