using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Layout.Tables;
using EscMark.Markdown.Parsing;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Layout;

/// <summary>
/// Lays out width-independent <see cref="ParsedMarkdown"/> blocks into wrapped visual lines using flat slab arenas
/// and parallel chunk composition for large documents.
/// </summary>
internal sealed class LayoutComposer
{
    private const int ParallelBlockThreshold = 256;

    private readonly SpanWordWrapper _wrapper = new();
    private readonly SpaceCache _spaces = new();
    private readonly HeadingBlockLayout _headingLayout = new();
    private readonly ParagraphBlockLayout _paragraphLayout = new();
    private readonly CodeBlockLayout _codeBlockLayout = new();
    private readonly ThematicBreakLayout _thematicBreakLayout = new();
    private readonly TableBlockLayout _tableLayout = new();
    private readonly ImageBlockLayout _imageLayout = new();

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public DocumentLayout Compose(ParsedMarkdown document, int maxColumns, bool useScaledHeadings)
    {
        ArgumentNullException.ThrowIfNull(document);
        int width = Math.Max(maxColumns, 16);

        IReadOnlyList<MarkdownBlock> blocks = document.Blocks;
        int blockCount = blocks.Count;
        if (blockCount == 0)
        {
            return new DocumentLayout
            {
                MaxColumns = width,
                Lines = [],
                LineMemory = ReadOnlyMemory<StyledLine>.Empty,
                BlockLineStarts = [],
                HeadingLineIndices = [],
                CodeBlocks = [],
                Images = [],
                ImageStrips = [],
            };
        }

        if (blockCount < ParallelBlockThreshold || Environment.ProcessorCount <= 1)
        {
            return ComposeSingleThreaded(blocks, width, useScaledHeadings);
        }

        return ComposeParallel(blocks, width, useScaledHeadings);
    }

    private DocumentLayout ComposeSingleThreaded(IReadOnlyList<MarkdownBlock> blocks, int width, bool useScaledHeadings)
    {
        int blockCount = blocks.Count;
        List<StyledLine> lines = new(blockCount * 2);
        int[] blockLineStarts = new int[blockCount];
        List<int> headingIndices = [];
        List<CodeBlockRegion> codeBlocks = [];
        List<ImageRegion> images = [];
        List<ImageStripRegion> imageStrips = [];
        SpanSlabArena arena = new(Math.Min(4096, Math.Max(256, blockCount * 2)));
        LayoutContext context = new(width, useScaledHeadings, _wrapper, _spaces, arena, headingIndices, codeBlocks, images, imageStrips);

        for (int i = 0; i < blockCount; i++)
        {
            blockLineStarts[i] = lines.Count;
            DispatchBlock(blocks[i], context, lines);
        }

        StyledLine[] finalLines = [.. lines];
        return new DocumentLayout
        {
            MaxColumns = width,
            Lines = finalLines,
            LineMemory = finalLines,
            BlockLineStarts = blockLineStarts,
            HeadingLineIndices = headingIndices,
            CodeBlocks = codeBlocks,
            Images = images,
            ImageStrips = imageStrips,
        };
    }

    private DocumentLayout ComposeParallel(IReadOnlyList<MarkdownBlock> blocks, int width, bool useScaledHeadings)
    {
        int blockCount = blocks.Count;
        int workers = Math.Clamp(Environment.ProcessorCount / 2, 2, 8);
        int chunkSize = Math.Max(64, (blockCount + workers - 1) / workers);
        int chunkCount = (blockCount + chunkSize - 1) / chunkSize;
        ChunkResult[] chunks = new ChunkResult[chunkCount];

        Parallel.For(0, chunkCount, chunkIdx =>
        {
            int start = chunkIdx * chunkSize;
            int end = Math.Min(blockCount, start + chunkSize);
            int count = end - start;

            List<StyledLine> localLines = new(count * 2);
            int[] localStarts = new int[count];
            List<int> localHeadings = [];
            List<CodeBlockRegion> localCodeBlocks = [];
            List<ImageRegion> localImages = [];
            List<ImageStripRegion> localImageStrips = [];
            SpanSlabArena arena = new(Math.Min(8192, Math.Max(512, count * 2)));
            LayoutContext ctx = new(width, useScaledHeadings, _wrapper, _spaces, arena, localHeadings, localCodeBlocks, localImages, localImageStrips);

            for (int i = 0; i < count; i++)
            {
                localStarts[i] = localLines.Count;
                DispatchBlock(blocks[start + i], ctx, localLines);
            }

            chunks[chunkIdx] = new ChunkResult(localLines, localStarts, localHeadings, localCodeBlocks, localImages, localImageStrips);
        });

        int totalLines = 0;
        int totalHeadings = 0;
        int totalCodeBlocks = 0;
        int totalImages = 0;
        int totalImageStrips = 0;
        for (int c = 0; c < chunkCount; c++)
        {
            totalLines += chunks[c].Lines.Count;
            totalHeadings += chunks[c].Headings.Count;
            totalCodeBlocks += chunks[c].CodeBlocks.Count;
            totalImages += chunks[c].Images.Count;
            totalImageStrips += chunks[c].ImageStrips.Count;
        }

        StyledLine[] finalLines = new StyledLine[totalLines];
        int[] blockLineStarts = new int[blockCount];
        int[] headingIndices = new int[totalHeadings];
        CodeBlockRegion[] codeBlocks = new CodeBlockRegion[totalCodeBlocks];
        ImageRegion[] images = new ImageRegion[totalImages];
        ImageStripRegion[] imageStrips = new ImageStripRegion[totalImageStrips];

        int lineOffset = 0;
        int blockOffset = 0;
        int headingOffset = 0;
        int codeOffset = 0;
        int imageOffset = 0;
        int stripOffset = 0;

        for (int c = 0; c < chunkCount; c++)
        {
            ChunkResult chunk = chunks[c];
            ReadOnlySpan<StyledLine> srcLines = CollectionsMarshal.AsSpan(chunk.Lines);
            if (codeOffset == 0 && imageOffset == 0 && stripOffset == 0)
            {
                srcLines.CopyTo(finalLines.AsSpan(lineOffset, srcLines.Length));
            }
            else
            {
                for (int i = 0; i < srcLines.Length; i++)
                {
                    StyledLine ln = srcLines[i];
                    if (ln.CodeBlockId is { } cbId)
                    {
                        ln = new StyledLine(
                            ln.Spans,
                            ln.SourceOffset,
                            ln.HeadingLevel,
                            ln.SourceLineNumber,
                            ln.HasBottomRule,
                            new CodeBlockId(cbId.Value + codeOffset),
                            imageId: null,
                            ln.IsCodeFrameLine);
                    }
                    else if (ln.ImageId is { } imgId)
                    {
                        ln = new StyledLine(
                            ln.Spans,
                            ln.SourceOffset,
                            ln.HeadingLevel,
                            ln.SourceLineNumber,
                            ln.HasBottomRule,
                            codeBlockId: null,
                            new ImageId(imgId.Value + imageOffset),
                            ln.IsCodeFrameLine);
                    }
                    else if (ln.ImageStripId is { } stripId)
                    {
                        ln = new StyledLine(
                            ln.Spans,
                            ln.SourceOffset,
                            ln.HeadingLevel,
                            ln.SourceLineNumber,
                            ln.HasBottomRule,
                            codeBlockId: null,
                            imageId: null,
                            ln.IsCodeFrameLine,
                            new ImageStripId(stripId.Value + stripOffset));
                    }

                    finalLines[lineOffset + i] = ln;
                }
            }

            int[] srcStarts = chunk.BlockStarts;
            for (int i = 0; i < srcStarts.Length; i++)
            {
                blockLineStarts[blockOffset + i] = srcStarts[i] + lineOffset;
            }

            List<int> srcHeadings = chunk.Headings;
            for (int i = 0; i < srcHeadings.Count; i++)
            {
                headingIndices[headingOffset + i] = srcHeadings[i] + lineOffset;
            }

            List<CodeBlockRegion> srcCode = chunk.CodeBlocks;
            for (int i = 0; i < srcCode.Count; i++)
            {
                CodeBlockRegion cb = srcCode[i];
                codeBlocks[codeOffset + i] = new CodeBlockRegion
                {
                    Id = new CodeBlockId(cb.Id.Value + codeOffset),
                    Frame = new CodeBlockFrameMetrics
                    {
                        HeaderLineIndex = cb.Frame.HeaderLineIndex + lineOffset,
                        EndLineIndex = cb.Frame.EndLineIndex + lineOffset,
                        BlockquoteColumns = cb.Frame.BlockquoteColumns,
                        BoxContentColumns = cb.Frame.BoxContentColumns,
                        MaxContentColumns = cb.Frame.MaxContentColumns,
                        BoxEndColumn = cb.Frame.BoxEndColumn,
                    },
                    LanguageLabel = cb.LanguageLabel,
                    RawCode = cb.RawCode,
                };
            }

            List<ImageRegion> srcImg = chunk.Images;
            for (int i = 0; i < srcImg.Count; i++)
            {
                ImageRegion img = srcImg[i];
                images[imageOffset + i] = new ImageRegion
                {
                    Id = new ImageId(img.Id.Value + imageOffset),
                    Source = img.Source,
                    AltText = img.AltText,
                    LinkTarget = img.LinkTarget,
                    VisualLineIndex = img.VisualLineIndex + lineOffset,
                    SourceLineNumber = img.SourceLineNumber,
                    BlockquoteColumns = img.BlockquoteColumns,
                    SourceOffset = img.SourceOffset,
                    DarkSource = img.DarkSource,
                    LightSource = img.LightSource,
                    PreferredWidthPx = img.PreferredWidthPx,
                    PreferredHeightPx = img.PreferredHeightPx,
                    Centered = img.Centered,
                };
            }

            List<ImageStripRegion> srcStrips = chunk.ImageStrips;
            for (int i = 0; i < srcStrips.Count; i++)
            {
                ImageStripRegion st = srcStrips[i];
                imageStrips[stripOffset + i] = new ImageStripRegion
                {
                    Id = new ImageStripId(st.Id.Value + stripOffset),
                    Items = st.Items,
                    VisualLineIndex = st.VisualLineIndex + lineOffset,
                    SourceLineNumber = st.SourceLineNumber,
                    BlockquoteColumns = st.BlockquoteColumns,
                    SourceOffset = st.SourceOffset,
                    Centered = st.Centered,
                };
            }

            lineOffset += srcLines.Length;
            blockOffset += srcStarts.Length;
            headingOffset += srcHeadings.Count;
            codeOffset += srcCode.Count;
            imageOffset += srcImg.Count;
            stripOffset += srcStrips.Count;
        }

        return new DocumentLayout
        {
            MaxColumns = width,
            Lines = finalLines,
            LineMemory = finalLines,
            BlockLineStarts = blockLineStarts,
            HeadingLineIndices = headingIndices,
            CodeBlocks = codeBlocks,
            Images = images,
            ImageStrips = imageStrips,
        };
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void DispatchBlock(MarkdownBlock block, LayoutContext context, List<StyledLine> lines)
    {
        switch (block)
        {
            case MarkdownBlock.StyledText or MarkdownBlock.BlankLine:
                _paragraphLayout.LayoutBlock(block, context, lines);
                break;
            case MarkdownBlock.Heading:
                _headingLayout.LayoutBlock(block, context, lines);
                break;
            case MarkdownBlock.CodeFence:
                _codeBlockLayout.LayoutBlock(block, context, lines);
                break;
            case MarkdownBlock.Table:
                _tableLayout.LayoutBlock(block, context, lines);
                break;
            case MarkdownBlock.HorizontalRule:
                _thematicBreakLayout.LayoutBlock(block, context, lines);
                break;
            case MarkdownBlock.Image or MarkdownBlock.ImageStrip:
                _imageLayout.LayoutBlock(block, context, lines);
                break;
        }
    }

    private readonly struct ChunkResult
    {
        public ChunkResult(
            List<StyledLine> lines,
            int[] blockStarts,
            List<int> headings,
            List<CodeBlockRegion> codeBlocks,
            List<ImageRegion> images,
            List<ImageStripRegion> imageStrips)
        {
            Lines = lines;
            BlockStarts = blockStarts;
            Headings = headings;
            CodeBlocks = codeBlocks;
            Images = images;
            ImageStrips = imageStrips;
        }

        public List<StyledLine> Lines { get; }
        public int[] BlockStarts { get; }
        public List<int> Headings { get; }
        public List<CodeBlockRegion> CodeBlocks { get; }
        public List<ImageRegion> Images { get; }
        public List<ImageStripRegion> ImageStrips { get; }
    }
}
