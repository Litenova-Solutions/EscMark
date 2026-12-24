using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Layout.Tables;
using EscMark.Markdown.Parsing;

namespace EscMark.Markdown.Layout;

/// <summary>
/// Lays out width-independent <see cref="ParsedMarkdown"/> blocks into wrapped visual lines using per-block <see cref="IBlockLayout"/> strategies.
/// </summary>
internal sealed class LayoutComposer
{
    private readonly SpanWordWrapper _wrapper = new();
    private readonly SpaceCache _spaces = new();
    private readonly FrozenDictionary<Type, IBlockLayout> _strategies;

    public LayoutComposer()
    {
        ParagraphBlockLayout paragraphLayout = new();
        _strategies = new Dictionary<Type, IBlockLayout>
        {
            [typeof(MarkdownBlock.Heading)] = new HeadingBlockLayout(),
            [typeof(MarkdownBlock.StyledText)] = paragraphLayout,
            [typeof(MarkdownBlock.BlankLine)] = paragraphLayout,
            [typeof(MarkdownBlock.CodeFence)] = new CodeBlockLayout(),
            [typeof(MarkdownBlock.HorizontalRule)] = new ThematicBreakLayout(),
            [typeof(MarkdownBlock.Table)] = new TableBlockLayout(),
            [typeof(MarkdownBlock.Image)] = new ImageBlockLayout(),
        }.ToFrozenDictionary();
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public DocumentLayout Compose(ParsedMarkdown document, int maxColumns, bool useScaledHeadings)
    {
        ArgumentNullException.ThrowIfNull(document);
        int width = Math.Max(maxColumns, 16);

        if (document.Blocks.Count == 0)
        {
            return new DocumentLayout
            {
                MaxColumns = width,
                Lines = [],
                BlockLineStarts = [],
                HeadingLineIndices = [],
                CodeBlocks = [],
            };
        }

        List<StyledLine> lines = new(document.Blocks.Count * 2);
        List<int> blockLineStarts = new(document.Blocks.Count);
        List<int> headingIndices = [];
        List<CodeBlockRegion> codeBlocks = [];
        LayoutContext context = new(width, useScaledHeadings, _wrapper, _spaces, headingIndices, codeBlocks);

        foreach (MarkdownBlock block in document.Blocks)
        {
            blockLineStarts.Add(lines.Count);
            if (_strategies.TryGetValue(block.GetType(), out IBlockLayout? strategy))
            {
                strategy.LayoutBlock(block, context, lines);
            }
        }

        return new DocumentLayout
        {
            MaxColumns = width,
            Lines = lines,
            BlockLineStarts = blockLineStarts,
            HeadingLineIndices = headingIndices,
            CodeBlocks = codeBlocks,
            Images = context.Images,
        };
    }
}
