using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Layout.Regions;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Parsing.Extensions;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Layout;

/// <summary>
/// Shared per-pass layout state and direct-arena formatting helpers passed to <see cref="IBlockLayout"/> strategies.
/// </summary>
internal sealed class LayoutContext
{
    internal const int BlockquoteIndentColumns = 2;

    internal static readonly StyledSpan BlockquoteBarSpan = new("\u258E ", MarkdownStyles.BlockquoteBar);
    internal static readonly StyledSpan CalloutIndentSpan = new("  ", MarkdownStyles.Marker);

    public LayoutContext(
        int maxColumns,
        bool useScaledHeadings,
        SpanWordWrapper wrapper,
        SpaceCache spaces,
        SpanSlabArena arena,
        List<int> headingIndices,
        List<CodeBlockRegion> codeBlocks,
        List<ImageRegion> images,
        List<ImageStripRegion> imageStrips,
        List<InlineImageRegion> inlineImages,
        List<DiagramRegion> diagrams,
        List<DetailsRegion> detailsSections,
        List<CalloutRegion> callouts,
        List<TaskCheckboxRegion> taskCheckboxes,
        List<DocumentHeading> headings)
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
        InlineImages = inlineImages;
        Diagrams = diagrams;
        DetailsSections = detailsSections;
        Callouts = callouts;
        TaskCheckboxes = taskCheckboxes;
        Headings = headings;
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

    public List<InlineImageRegion> InlineImages { get; }

    public List<DiagramRegion> Diagrams { get; }

    public List<DetailsRegion> DetailsSections { get; }

    public List<CalloutRegion> Callouts { get; }

    public List<TaskCheckboxRegion> TaskCheckboxes { get; }

    public List<DocumentHeading> Headings { get; }

    public Stack<(DetailsSectionId Id, int SummaryLine, int BodyStart, bool IsOpen, int? SourceLine)> OpenDetails { get; } = [];

    public Stack<(AlertKind Kind, int StartLine, int BlockquoteCols)> OpenCallouts { get; } = [];

    public void AppendBlockquoteBars(ref int mark, int depth)
    {
        int calloutDepth = OpenCallouts.Count > 0 ? OpenCallouts.Peek().BlockquoteCols / BlockquoteIndentColumns : 0;
        for (int i = 0; i < depth; i++)
        {
            Arena.Add(i < calloutDepth ? CalloutIndentSpan : BlockquoteBarSpan, ref mark);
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
            bool insideCallout = OpenCallouts.Count > 0 && OpenCallouts.Peek().BlockquoteCols >= BlockquoteIndentColumns;
            return Arena.Single(insideCallout ? CalloutIndentSpan : BlockquoteBarSpan);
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
