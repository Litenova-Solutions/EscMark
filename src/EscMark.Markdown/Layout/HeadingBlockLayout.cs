using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Layout.Regions;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Parsing.Extensions;
using EscMark.Markdown.Layout.Blocks;

namespace EscMark.Markdown.Layout;

/// <summary>
/// Lays out <see cref="MarkdownBlock.Heading"/> blocks with optional heading-scale wrap widths and bottom rules.
/// </summary>
internal sealed class HeadingBlockLayout : IBlockLayout
{
    public void LayoutBlock(MarkdownBlock block, LayoutContext context, List<StyledLine> output)
    {
        if (block is not MarkdownBlock.Heading heading)
        {
            return;
        }

        int startLineIdx = output.Count;
        context.HeadingIndices.Add(startLineIdx);

        int bqCols = heading.BlockquoteDepth * LayoutContext.BlockquoteIndentColumns;
        int wrapWidth = Math.Max(8, context.MaxColumns - bqCols);
        if (context.UseScaledHeadings && heading.Level is 1 or 2 or 3)
        {
            float scale = heading.Level switch
            {
                1 => 1.62f,
                2 => 1.37f,
                _ => 1.17f,
            };
            wrapWidth = Math.Max(8, (int)MathF.Floor(wrapWidth / scale));
        }

        context.Wrapper.WrapIntoLines(
            heading.Spans,
            wrapWidth,
            wrapWidth,
            heading.BlockquoteDepth,
            listMarkerWidth: 0,
            heading.SourceOffset,
            heading.SourceLine,
            heading.Level,
            bottomRuleOnLastLine: heading.Level is 1 or 2,
            context,
            output,
            centered: heading.Centered || heading.Alignment == TextAlignment.Center);

        if (heading.InlineImages.Count > 0)
        {
            InlineImageRegionCollector.CollectFromRange(output, startLineIdx, heading.InlineImages, context);
        }

        string title = string.Concat(heading.Spans.ToArray().Select(static s => s.Text)).Trim();
        context.Headings.Add(new DocumentHeading
        {
            Level = heading.Level,
            Title = title,
            VisualLineIndex = startLineIdx,
            SourceLineNumber = heading.SourceLine,
            AnchorSlug = HeadingSlugifier.Slugify(title),
        });
    }
}
