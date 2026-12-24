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

        int bqCols = codeBlock.BlockquoteDepth * LayoutContext.BlockquoteIndentColumns;
        int effective = Math.Max(12, context.MaxColumns - bqCols);
        int maxContent = MeasureMaxLineWidth(codeBlock.Lines);
        int maxAllowed = Math.Max(8, effective - BorderPadding - 2);
        int boxContentWidth = Math.Clamp(Math.Max(MinimumBoxWidth, maxContent), 8, maxAllowed);
        int innerWidth = boxContentWidth + BorderPadding;

        CodeBlockId blockId = new(context.CodeBlocks.Count);
        int headerLineIdx = output.Count;
        List<StyledSpan> bqOnlySpans = BuildBlockquotePrefix(codeBlock.BlockquoteDepth, context);

        output.Add(CreateFrameLine(bqOnlySpans, codeBlock.SourceOffset, codeBlock.SourceLine, blockId));

        for (int i = 0; i < codeBlock.Lines.Count; i++)
        {
            output.Add(new StyledLine
            {
                Spans = codeBlock.Lines[i].Spans,
                SourceOffset = codeBlock.SourceOffset,
                HeadingLevel = 0,
                SourceLineNumber = codeBlock.SourceLine is { } src ? src + i + 1 : null,
                CodeBlockId = blockId,
                IsCodeFrameLine = false,
            });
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

    private static int MeasureMaxLineWidth(IReadOnlyList<StyledTextRow> lines)
    {
        int maxContent = 0;
        for (int i = 0; i < lines.Count; i++)
        {
            int width = SpanWordWrapper.Measure(lines[i].Spans);
            if (width > maxContent)
            {
                maxContent = width;
            }
        }

        return maxContent;
    }

    private static List<StyledSpan> BuildBlockquotePrefix(int depth, LayoutContext context)
    {
        List<StyledSpan> spans = [];
        if (depth > 0)
        {
            context.AppendBlockquoteBars(spans, depth);
        }

        return spans;
    }

    private static StyledLine CreateFrameLine(
        List<StyledSpan> bqOnlySpans,
        int sourceOffset,
        int? sourceLineNumber,
        CodeBlockId blockId)
        => new()
        {
            Spans = bqOnlySpans,
            SourceOffset = sourceOffset,
            HeadingLevel = 0,
            SourceLineNumber = sourceLineNumber,
            CodeBlockId = blockId,
            IsCodeFrameLine = true,
        };
}
