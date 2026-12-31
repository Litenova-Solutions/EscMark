using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Layout.Regions;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Parsing.Extensions;
using EscMark.Markdown.Layout.Blocks;

namespace EscMark.Markdown.Layout;

/// <summary>
/// Lays out <see cref="MarkdownBlock.StyledText"/> and <see cref="MarkdownBlock.BlankLine"/> blocks directly into the layout arena.
/// </summary>
internal sealed class ParagraphBlockLayout : IBlockLayout
{
    public void LayoutBlock(MarkdownBlock block, LayoutContext context, List<StyledLine> output)
    {
        switch (block)
        {
            case MarkdownBlock.StyledText text:
                LayoutStyledText(text, context, output);
                break;
            case MarkdownBlock.BlankLine blank:
                LayoutBlankLine(blank, context, output);
                break;
        }
    }

    private static void LayoutStyledText(MarkdownBlock.StyledText block, LayoutContext context, List<StyledLine> output)
    {
        int startLineIdx = output.Count;
        int bqCols = block.BlockquoteDepth * LayoutContext.BlockquoteIndentColumns;
        int firstLineWidth = Math.Max(8, context.MaxColumns - bqCols);
        int continuationWidth = Math.Max(8, firstLineWidth - block.ListMarkerWidth);

        context.Wrapper.WrapIntoLines(
            block.Spans,
            firstLineWidth,
            continuationWidth,
            block.BlockquoteDepth,
            block.ListMarkerWidth,
            block.SourceOffset,
            block.SourceLine,
            headingLevel: 0,
            bottomRuleOnLastLine: false,
            context,
            output,
            centered: block.Centered || block.Alignment == TextAlignment.Center);

        if (block.InlineImages.Count > 0)
        {
            InlineImageRegionCollector.CollectFromRange(output, startLineIdx, block.InlineImages, context);
        }

        if (block.TaskCheckbox is { } cb)
        {
            int startCol = bqCols + cb.MarkerStartColumn;
            context.TaskCheckboxes.Add(new TaskCheckboxRegion
            {
                VisualLineIndex = startLineIdx,
                StartColumn = startCol,
                EndColumnExclusive = startCol + 3,
                SourceLine = cb.SourceLine,
                BracketContentOffset = cb.BracketContentOffset,
                IsChecked = cb.IsChecked,
            });
        }
    }

    private static void LayoutBlankLine(MarkdownBlock.BlankLine block, LayoutContext context, List<StyledLine> output)
    {
        if (block.BlockquoteDepth == 0)
        {
            output.Add(new StyledLine(ReadOnlyMemory<StyledSpan>.Empty, block.SourceOffset));
            return;
        }

        output.Add(new StyledLine(context.BuildBlockquoteOnlySpans(block.BlockquoteDepth), block.SourceOffset));
    }
}
