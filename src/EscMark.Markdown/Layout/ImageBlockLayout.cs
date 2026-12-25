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
        ReadOnlyMemory<StyledSpan> bqOnlySpans = context.BuildBlockquoteOnlySpans(image.BlockquoteDepth);

        output.Add(new StyledLine(
            bqOnlySpans,
            image.SourceOffset,
            headingLevel: 0,
            sourceLineNumber: image.SourceLine,
            imageId: id));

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
            DarkSource = image.DarkSource,
            LightSource = image.LightSource,
            PreferredWidthPx = image.PreferredWidthPx,
            PreferredHeightPx = image.PreferredHeightPx,
            Centered = image.Centered,
        });
    }
}
