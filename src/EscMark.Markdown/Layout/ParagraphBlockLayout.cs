using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;

namespace EscMark.Markdown.Layout;

/// <summary>
/// Lays out <see cref="MarkdownBlock.StyledText"/> and <see cref="MarkdownBlock.BlankLine"/> blocks.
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
        int bqCols = block.BlockquoteDepth * LayoutContext.BlockquoteIndentColumns;
        int firstLineWidth = Math.Max(8, context.MaxColumns - bqCols);
        int continuationWidth = Math.Max(8, firstLineWidth - block.ListMarkerWidth);

        List<List<StyledSpan>> wrapped = context.Wrapper.Wrap(block.Spans, firstLineWidth, continuationWidth);
        for (int i = 0; i < wrapped.Count; i++)
        {
            List<StyledSpan> rowSpans = new(wrapped[i].Count + block.BlockquoteDepth + 1);
            context.AppendBlockquoteBars(rowSpans, block.BlockquoteDepth);
            if (i > 0 && block.ListMarkerWidth > 0)
            {
                rowSpans.Add(new StyledSpan(context.Spaces.Get(block.ListMarkerWidth), TextStyle.Default));
            }

            rowSpans.AddRange(wrapped[i]);
            output.Add(new StyledLine
            {
                Spans = rowSpans,
                SourceOffset = block.SourceOffset,
                HeadingLevel = 0,
                SourceLineNumber = i == 0 ? block.SourceLine : null,
            });
        }
    }

    private static void LayoutBlankLine(MarkdownBlock.BlankLine block, LayoutContext context, List<StyledLine> output)
    {
        if (block.BlockquoteDepth == 0)
        {
            output.Add(new StyledLine
            {
                Spans = Array.Empty<StyledSpan>(),
                SourceOffset = block.SourceOffset,
            });
            return;
        }

        List<StyledSpan> spans = new(block.BlockquoteDepth);
        context.AppendBlockquoteBars(spans, block.BlockquoteDepth);
        output.Add(new StyledLine
        {
            Spans = spans,
            SourceOffset = block.SourceOffset,
        });
    }
}
