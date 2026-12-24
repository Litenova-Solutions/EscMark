using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Layout;

/// <summary>
/// Shared layout state and formatting helpers passed to <see cref="IBlockLayout"/> strategies during a single layout pass.
/// </summary>
internal sealed class LayoutContext
{
    internal const int BlockquoteIndentColumns = 2;

    private static readonly StyledSpan BlockquoteBarSpan = new("▎ ", MarkdownStyles.BlockquoteBar);

    public LayoutContext(
        int maxColumns,
        bool useScaledHeadings,
        SpanWordWrapper wrapper,
        SpaceCache spaces,
        List<int> headingIndices,
        List<CodeBlockRegion> codeBlocks)
    {
        MaxColumns = maxColumns;
        UseScaledHeadings = useScaledHeadings;
        Wrapper = wrapper;
        Spaces = spaces;
        HeadingIndices = headingIndices;
        CodeBlocks = codeBlocks;
    }

    public int MaxColumns { get; }

    public bool UseScaledHeadings { get; }

    public SpanWordWrapper Wrapper { get; }

    public SpaceCache Spaces { get; }

    public List<int> HeadingIndices { get; }

    public List<CodeBlockRegion> CodeBlocks { get; }

    public List<ImageRegion> Images { get; } = [];

    public void AppendBlockquoteBars(List<StyledSpan> spans, int depth)
    {
        for (int i = 0; i < depth; i++)
        {
            spans.Add(BlockquoteBarSpan);
        }
    }

    public StyledLine BuildBoxLine(int blockquoteDepth, List<StyledSpan> bodySpans, int sourceOffset, int? sourceLineNumber)
    {
        if (blockquoteDepth == 0)
        {
            return new StyledLine
            {
                Spans = bodySpans,
                SourceOffset = sourceOffset,
                HeadingLevel = 0,
                SourceLineNumber = sourceLineNumber,
            };
        }

        List<StyledSpan> combined = new(bodySpans.Count + blockquoteDepth);
        AppendBlockquoteBars(combined, blockquoteDepth);
        combined.AddRange(bodySpans);
        return new StyledLine
        {
            Spans = combined,
            SourceOffset = sourceOffset,
            HeadingLevel = 0,
            SourceLineNumber = sourceLineNumber,
        };
    }
}
