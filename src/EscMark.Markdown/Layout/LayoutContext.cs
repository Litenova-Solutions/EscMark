using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Layout;

/// <summary>
/// Shared per-pass layout state and direct-arena formatting helpers passed to <see cref="IBlockLayout"/> strategies.
/// </summary>
internal sealed class LayoutContext
{
    internal const int BlockquoteIndentColumns = 2;

    internal static readonly StyledSpan BlockquoteBarSpan = new("▎ ", MarkdownStyles.BlockquoteBar);

    public LayoutContext(
        int maxColumns,
        bool useScaledHeadings,
        SpanWordWrapper wrapper,
        SpaceCache spaces,
        SpanSlabArena arena,
        List<int> headingIndices,
        List<CodeBlockRegion> codeBlocks,
        List<ImageRegion> images,
        List<ImageStripRegion> imageStrips)
    {
        MaxColumns = maxColumns;
        UseScaledHeadings = useScaledHeadings;
        Wrapper = wrapper;
        Spaces = spaces;
        Arena = arena;
        HeadingIndices = headingIndices;
        CodeBlocks = codeBlocks;
        Images = images;
        ImageStrips = imageStrips;
    }

    public int MaxColumns { get; }

    public bool UseScaledHeadings { get; }

    public SpanWordWrapper Wrapper { get; }

    public SpaceCache Spaces { get; }

    public SpanSlabArena Arena { get; }

    public List<int> HeadingIndices { get; }

    public List<CodeBlockRegion> CodeBlocks { get; }

    public List<ImageRegion> Images { get; }

    public List<ImageStripRegion> ImageStrips { get; }

    public void AppendBlockquoteBars(ref int mark, int depth)
    {
        for (int i = 0; i < depth; i++)
        {
            Arena.Add(BlockquoteBarSpan, ref mark);
        }
    }

    public ReadOnlyMemory<StyledSpan> BuildBlockquoteOnlySpans(int depth)
    {
        if (depth <= 0)
        {
            return ReadOnlyMemory<StyledSpan>.Empty;
        }

        if (depth == 1)
        {
            return Arena.Single(BlockquoteBarSpan);
        }

        int mark = Arena.Begin();
        AppendBlockquoteBars(ref mark, depth);
        return Arena.Commit(mark);
    }

    public StyledLine BuildBoxLine(int blockquoteDepth, ReadOnlyMemory<StyledSpan> bodySpans, int sourceOffset, int? sourceLineNumber)
    {
        if (blockquoteDepth == 0)
        {
            return new StyledLine(bodySpans, sourceOffset, headingLevel: 0, sourceLineNumber: sourceLineNumber);
        }

        int mark = Arena.Begin();
        AppendBlockquoteBars(ref mark, blockquoteDepth);
        Arena.AddRange(bodySpans.Span, ref mark);
        return new StyledLine(Arena.Commit(mark), sourceOffset, headingLevel: 0, sourceLineNumber: sourceLineNumber);
    }
}
