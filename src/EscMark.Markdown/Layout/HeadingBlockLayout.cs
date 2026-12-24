using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Parsing;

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

        context.HeadingIndices.Add(output.Count);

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

        List<List<StyledSpan>> wrapped = context.Wrapper.Wrap(heading.Spans, wrapWidth, wrapWidth);
        for (int i = 0; i < wrapped.Count; i++)
        {
            List<StyledSpan> rowSpans = new(wrapped[i].Count + heading.BlockquoteDepth);
            context.AppendBlockquoteBars(rowSpans, heading.BlockquoteDepth);
            rowSpans.AddRange(wrapped[i]);
            bool hasBottomRule = heading.Level is 1 or 2 && i == wrapped.Count - 1;
            output.Add(new StyledLine
            {
                Spans = rowSpans,
                SourceOffset = heading.SourceOffset,
                HeadingLevel = heading.Level,
                SourceLineNumber = i == 0 ? heading.SourceLine : null,
                HasBottomRule = hasBottomRule,
            });
        }
    }
}
