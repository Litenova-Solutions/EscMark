using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Layout.Regions;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Parsing.Extensions;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Layout.Blocks;

/// <summary>
/// Lays out <see cref="MarkdownBlock.DetailsStart"/>, <see cref="MarkdownBlock.DetailsEnd"/>,
/// <see cref="MarkdownBlock.CalloutStart"/>, and <see cref="MarkdownBlock.CalloutEnd"/> blocks and records their regions.
/// </summary>
internal sealed class DetailsAndCalloutLayout : IBlockLayout
{
    private static readonly StyledSpan OpenChevron = new("\u25BE ", new TextStyle(ColorSlot.AccentBlue, Flags: TextStyleFlags.Bold | TextStyleFlags.NonSelectable));
    private static readonly StyledSpan ClosedChevron = new("\u25B8 ", new TextStyle(ColorSlot.AccentBlue, Flags: TextStyleFlags.Bold | TextStyleFlags.NonSelectable));

    public void LayoutBlock(MarkdownBlock block, LayoutContext context, List<StyledLine> output)
    {
        switch (block)
        {
            case MarkdownBlock.DetailsStart start:
                LayoutDetailsStart(start, context, output);
                break;
            case MarkdownBlock.DetailsEnd end:
                LayoutDetailsEnd(end, context, output);
                break;
            case MarkdownBlock.CalloutStart calloutStart:
                context.OpenCallouts.Push((calloutStart.Kind, output.Count, calloutStart.BlockquoteDepth * LayoutContext.BlockquoteIndentColumns));
                break;
            case MarkdownBlock.CalloutEnd calloutEnd:
                LayoutCalloutEnd(calloutEnd, context, output);
                break;
        }
    }

    private static void LayoutDetailsStart(MarkdownBlock.DetailsStart start, LayoutContext context, List<StyledLine> output)
    {
        int summaryLineIndex = output.Count;
        int bqCols = start.BlockquoteDepth * LayoutContext.BlockquoteIndentColumns;
        int firstWidth = Math.Max(8, context.MaxColumns - bqCols);

        int mark = context.Arena.Begin();
        context.Arena.Add(start.IsInitiallyOpen ? OpenChevron : ClosedChevron, ref mark);
        context.Arena.AddRange(start.SummarySpans.Span, ref mark);
        ReadOnlyMemory<StyledSpan> combined = context.Arena.Commit(mark);

        context.Wrapper.WrapIntoLines(
            combined,
            firstWidth,
            Math.Max(8, firstWidth - 2),
            start.BlockquoteDepth,
            listMarkerWidth: 2,
            start.SourceOffset,
            start.SourceLine,
            headingLevel: 0,
            bottomRuleOnLastLine: false,
            context,
            output,
            centered: start.Alignment == TextAlignment.Center);

        if (start.InlineImages.Count > 0)
        {
            InlineImageRegionCollector.CollectFromRange(output, summaryLineIndex, start.InlineImages, context);
        }

        context.OpenDetails.Push((start.Id, summaryLineIndex, output.Count, start.IsInitiallyOpen, start.SourceLine));
    }

    private static void LayoutDetailsEnd(MarkdownBlock.DetailsEnd end, LayoutContext context, List<StyledLine> output)
    {
        if (context.OpenDetails.Count == 0)
        {
            return;
        }

        (DetailsSectionId id, int summaryLine, int bodyStart, bool isOpen, int? srcLine) = context.OpenDetails.Pop();
        context.DetailsSections.Add(new DetailsRegion
        {
            Id = id,
            SummaryLineIndex = summaryLine,
            BodyStartLineIndex = bodyStart,
            BodyEndLineIndexExclusive = Math.Max(bodyStart, output.Count),
            IsInitiallyOpen = isOpen,
            SourceLineNumber = srcLine,
        });
    }

    private static void LayoutCalloutEnd(MarkdownBlock.CalloutEnd end, LayoutContext context, List<StyledLine> output)
    {
        if (context.OpenCallouts.Count == 0)
        {
            return;
        }

        (AlertKind kind, int startLine, int bqCols) = context.OpenCallouts.Pop();
        context.Callouts.Add(new CalloutRegion
        {
            Kind = kind,
            StartVisualLine = startLine,
            EndVisualLineExclusive = Math.Max(startLine, output.Count),
            TitleLineIndex = startLine,
            BlockquoteColumns = bqCols,
        });
    }
}
