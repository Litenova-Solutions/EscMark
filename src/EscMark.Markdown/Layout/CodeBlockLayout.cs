using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Parsing;

namespace EscMark.Markdown.Layout;

/// <summary>
/// Lays out <see cref="MarkdownBlock.CodeFence"/> blocks with pinned frame rows and untruncated scrollable code lines.
/// </summary>
internal sealed class CodeBlockLayout : IBlockLayout
{
    private const int MinimumBoxWidth = 24;
    private const int BorderPadding = 2;

    public void LayoutBlock(MarkdownBlock block, LayoutContext context, List<StyledLine> output)
    {
        if (block is not MarkdownBlock.CodeFence codeBlock)
        {
            return;
        }

        ReadOnlySpan<StyledTextRow> codeLines = codeBlock.Lines.Span;
        int bqCols = codeBlock.BlockquoteDepth * LayoutContext.BlockquoteIndentColumns;
        int effective = Math.Max(12, context.MaxColumns - bqCols);
        int maxContent = MeasureMaxLineWidth(codeLines);
        int maxAllowed = Math.Max(8, effective - BorderPadding - 2);
        int boxContentWidth = Math.Clamp(Math.Max(MinimumBoxWidth, maxContent), 8, maxAllowed);
        int innerWidth = boxContentWidth + BorderPadding;

        CodeBlockId blockId = new(context.CodeBlocks.Count);
        int headerLineIdx = output.Count;
        ReadOnlyMemory<StyledSpan> bqOnlySpans = context.BuildBlockquoteOnlySpans(codeBlock.BlockquoteDepth);

        output.Add(CreateFrameLine(bqOnlySpans, codeBlock.SourceOffset, codeBlock.SourceLine, blockId));

        for (int i = 0; i < codeLines.Length; i++)
        {
            output.Add(new StyledLine(
                codeLines[i].Spans,
                codeBlock.SourceOffset,
                headingLevel: 0,
                sourceLineNumber: codeBlock.SourceLine is { } src ? src + i + 1 : null,
                codeBlockId: blockId,
                isCodeFrameLine: false));
        }

        output.Add(CreateFrameLine(bqOnlySpans, codeBlock.SourceOffset, sourceLineNumber: null, blockId));

        CodeBlockFrameMetrics frame = new()
        {
            HeaderLineIndex = headerLineIdx,
            EndLineIndex = output.Count - 1,
            BlockquoteColumns = bqCols,
            BoxContentColumns = boxContentWidth,
            MaxContentColumns = maxContent,
            BoxEndColumn = bqCols + innerWidth + 2,
        };
        context.CodeBlocks.Add(new CodeBlockRegion
        {
            Id = blockId,
            Frame = frame,
            LanguageLabel = codeBlock.LanguageLabel,
            RawCode = codeBlock.RawCode,
        });
    }

    private static int MeasureMaxLineWidth(ReadOnlySpan<StyledTextRow> lines)
    {
        int maxContent = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            int width = SpanWordWrapper.Measure(lines[i].Spans.Span);
            if (width > maxContent)
            {
                maxContent = width;
            }
        }

        return maxContent;
    }

    private static StyledLine CreateFrameLine(
        ReadOnlyMemory<StyledSpan> bqOnlySpans,
        int sourceOffset,
        int? sourceLineNumber,
        CodeBlockId blockId)
        => new(
            bqOnlySpans,
            sourceOffset,
            headingLevel: 0,
            sourceLineNumber: sourceLineNumber,
            codeBlockId: blockId,
            isCodeFrameLine: true);
}
