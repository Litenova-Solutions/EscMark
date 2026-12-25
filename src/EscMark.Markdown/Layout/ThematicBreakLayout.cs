using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Layout;

/// <summary>
/// Lays out <see cref="MarkdownBlock.HorizontalRule"/> blocks as full-width box-drawing divider lines.
/// </summary>
internal sealed class ThematicBreakLayout : IBlockLayout
{
    private const int CachedRuleMaxWidth = 256;
    private static readonly string FullRuleLine = new('─', CachedRuleMaxWidth);

    public void LayoutBlock(MarkdownBlock block, LayoutContext context, List<StyledLine> output)
    {
        if (block is not MarkdownBlock.HorizontalRule rule)
        {
            return;
        }

        int bqCols = rule.BlockquoteDepth * LayoutContext.BlockquoteIndentColumns;
        int ruleWidth = Math.Max(4, context.MaxColumns - bqCols);
        ReadOnlyMemory<char> text = ruleWidth <= CachedRuleMaxWidth
            ? FullRuleLine.AsMemory(0, ruleWidth)
            : new string('─', ruleWidth).AsMemory();
        ReadOnlyMemory<StyledSpan> span = context.Arena.Single(new StyledSpan(text, MarkdownStyles.Border));
        output.Add(context.BuildBoxLine(rule.BlockquoteDepth, span, rule.SourceOffset, rule.SourceLine));
    }
}
