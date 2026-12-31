using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Parsing;

namespace EscMark.Markdown.Layout;

/// <summary>
/// Lays out <see cref="MarkdownBlock.Image"/> and <see cref="MarkdownBlock.ImageStrip"/> blocks as anchor lines and records their layout regions.
/// </summary>
internal sealed class ImageBlockLayout : IBlockLayout
{
    public void LayoutBlock(MarkdownBlock block, LayoutContext context, List<StyledLine> output)
    {
        if (block is MarkdownBlock.Image image)
        {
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
                WidthPercent = image.WidthPercent,
                ThemeVisibility = image.ThemeVisibility,
                Centered = image.Centered,
                Alignment = image.Alignment,
            });
            return;
        }

        if (block is MarkdownBlock.ImageStrip strip)
        {
            ImageStripId id = new(context.ImageStrips.Count);
            int visualLineIndex = output.Count;
            int bqCols = strip.BlockquoteDepth * LayoutContext.BlockquoteIndentColumns;
            ReadOnlyMemory<StyledSpan> bqOnlySpans = context.BuildBlockquoteOnlySpans(strip.BlockquoteDepth);

            output.Add(new StyledLine(
                bqOnlySpans,
                strip.SourceOffset,
                headingLevel: 0,
                sourceLineNumber: strip.SourceLine,
                imageStripId: id));

            context.ImageStrips.Add(new ImageStripRegion
            {
                Id = id,
                Items = strip.Items,
                VisualLineIndex = visualLineIndex,
                SourceLineNumber = strip.SourceLine,
                BlockquoteColumns = bqCols,
                SourceOffset = strip.SourceOffset,
                Centered = strip.Centered,
            });
        }
    }
}
