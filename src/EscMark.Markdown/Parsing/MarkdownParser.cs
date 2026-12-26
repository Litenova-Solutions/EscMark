using EscMark.Html.Abstractions;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Parsing.Html;
using EscMark.Markdown.Styling;
using EscMark.Markdown.Syntax;
using EscMark.Markdown.Tables;

namespace EscMark.Markdown.Parsing;

/// <summary>
/// Parses CommonMark and GitHub Flavored Markdown directly into a width-independent <see cref="ParsedMarkdown"/>
/// without intermediate AST allocations, parallelizing both section parsing and code-block highlighting on large documents.
/// </summary>
internal sealed class MarkdownParser
{
    private const int ParallelCodeBlockThreshold = 6;
    private const int ParallelSectionLineThreshold = 512;

    private readonly CodeBlockParser _codeBlocks;
    private readonly IHtmlParser _htmlParser;
    private readonly HtmlInlineStyleMapper _htmlStyles = new();

    public MarkdownParser(SyntaxHighlighter syntaxHighlighter, IHtmlParser htmlParser)
    {
        ArgumentNullException.ThrowIfNull(syntaxHighlighter);
        ArgumentNullException.ThrowIfNull(htmlParser);
        _codeBlocks = new CodeBlockParser(syntaxHighlighter);
        _htmlParser = htmlParser;
    }

    public ParsedMarkdown Parse(string markdown)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        if (markdown.Length == 0)
        {
            return ParsedMarkdown.Empty;
        }

        LinkReferenceMap references = LinkReferenceMap.Scan(markdown, out HashSet<int>? refDefLines);
        List<MarkdownBlockScanner.LineInfo> lines = MarkdownBlockScanner.SplitLineBounds(markdown.AsSpan());

        if (lines.Count >= ParallelSectionLineThreshold && Environment.ProcessorCount > 1)
        {
            int[] boundaries = FindSafeSectionBoundaries(markdown.AsSpan(), lines);
            if (boundaries.Length > 2)
            {
                return ParseParallelSections(markdown, lines, boundaries, references, refDefLines);
            }
        }

        return ParseSingleThreaded(markdown, lines, references, refDefLines);
    }

    private ParsedMarkdown ParseSingleThreaded(
        string markdown,
        List<MarkdownBlockScanner.LineInfo> lines,
        LinkReferenceMap references,
        HashSet<int>? refDefLines)
    {
        List<MarkdownBlock> blocks = new(Math.Max(16, lines.Count / 2));
        List<MarkdownBlockScanner.CodeBlockJob> codeJobs = [];
        SpanSlabArena arena = new(Math.Min(1536, Math.Max(256, lines.Count * 2)));
        DocumentLinkCollector links = new();
        MarkdownInlineParser inlines = new(markdown, links, references, _htmlParser, _htmlStyles);

        MarkdownBlockScanner scanner = new(markdown, inlines, _htmlParser, _htmlStyles, arena, refDefLines, blocks, codeJobs);
        scanner.ScanRange(lines, 0, lines.Count);
        ResolveCodeBlocks(markdown, blocks, codeJobs, arena);

        return new ParsedMarkdown
        {
            Blocks = blocks,
            Links = links.BuildUniqueList(),
        };
    }

    private ParsedMarkdown ParseParallelSections(
        string markdown,
        List<MarkdownBlockScanner.LineInfo> lines,
        int[] boundaries,
        LinkReferenceMap references,
        HashSet<int>? refDefLines)
    {
        int chunkCount = boundaries.Length - 1;
        SectionResult[] results = new SectionResult[chunkCount];

        Parallel.For(0, chunkCount, chunkIdx =>
        {
            int start = boundaries[chunkIdx];
            int end = boundaries[chunkIdx + 1];
            int lineSpan = end - start;

            List<MarkdownBlock> localBlocks = new(Math.Max(16, lineSpan / 2));
            List<MarkdownBlockScanner.CodeBlockJob> localJobs = [];
            SpanSlabArena localArena = new(Math.Min(1536, Math.Max(256, lineSpan * 2)));
            DocumentLinkCollector localLinks = new();
            MarkdownInlineParser inlines = new(markdown, localLinks, references, _htmlParser, _htmlStyles);

            MarkdownBlockScanner scanner = new(markdown, inlines, _htmlParser, _htmlStyles, localArena, refDefLines, localBlocks, localJobs);
            scanner.ScanRange(lines, start, end);

            for (int j = 0; j < localJobs.Count; j++)
            {
                MarkdownBlockScanner.CodeBlockJob job = localJobs[j];
                localBlocks[job.BlockIndex] = _codeBlocks.ParseFromSlices(
                    markdown,
                    job.LineSlices,
                    job.Info,
                    localArena,
                    job.BlockquoteDepth,
                    job.SourceOffset,
                    job.SourceLine);
            }

            results[chunkIdx] = new SectionResult(localBlocks, localLinks.BuildUniqueList());
        });

        int totalBlocks = 0;
        for (int c = 0; c < chunkCount; c++)
        {
            totalBlocks += results[c].Blocks.Count + 1;
        }

        List<MarkdownBlock> mergedBlocks = new(totalBlocks);
        DocumentLinkCollector mergedLinks = new();

        for (int c = 0; c < chunkCount; c++)
        {
            List<MarkdownBlock> chunkBlocks = results[c].Blocks;
            if (chunkBlocks.Count > 0)
            {
                if (mergedBlocks.Count > 0 && mergedBlocks[^1] is not MarkdownBlock.BlankLine && chunkBlocks[0] is not MarkdownBlock.BlankLine)
                {
                    mergedBlocks.Add(new MarkdownBlock.BlankLine
                    {
                        BlockquoteDepth = Math.Min(mergedBlocks[^1].BlockquoteDepth, chunkBlocks[0].BlockquoteDepth),
                        SourceOffset = chunkBlocks[0].SourceOffset,
                    });
                }

                mergedBlocks.AddRange(chunkBlocks);
            }

            IReadOnlyList<DocumentLink> chunkLinks = results[c].Links;
            for (int l = 0; l < chunkLinks.Count; l++)
            {
                mergedLinks.Add(chunkLinks[l].DisplayText, chunkLinks[l].Url);
            }
        }

        while (mergedBlocks.Count > 0 && mergedBlocks[^1] is MarkdownBlock.BlankLine)
        {
            mergedBlocks.RemoveAt(mergedBlocks.Count - 1);
        }

        return new ParsedMarkdown
        {
            Blocks = mergedBlocks,
            Links = mergedLinks.BuildUniqueList(),
        };
    }

    private static int[] FindSafeSectionBoundaries(ReadOnlySpan<char> src, List<MarkdownBlockScanner.LineInfo> lines)
    {
        int count = lines.Count;
        int workers = Math.Clamp(Environment.ProcessorCount / 2, 2, 8);
        int targetChunk = Math.Max(256, (count + workers - 1) / workers);
        List<int> boundaries = new(workers + 2) { 0 };
        int nextTarget = targetChunk;

        bool inFence = false;
        char fenceChar = '\0';
        int fenceLen = 0;
        bool inHtmlComment = false;
        bool prevBlank = true;

        for (int i = 0; i < count; i++)
        {
            MarkdownBlockScanner.LineInfo ln = lines[i];
            ReadOnlySpan<char> line = src.Slice(ln.Start, ln.Length);
            bool isBlank = line.IsWhiteSpace();

            if (inFence)
            {
                if (GfmTableSyntax.IsFenceClose(line, fenceChar, fenceLen))
                {
                    inFence = false;
                }

                prevBlank = false;
                continue;
            }

            if (inHtmlComment)
            {
                if (line.Contains("-->", StringComparison.Ordinal))
                {
                    inHtmlComment = false;
                }

                prevBlank = false;
                continue;
            }

            if (!isBlank && prevBlank && i >= nextTarget && IsSafeChunkStart(line))
            {
                boundaries.Add(i);
                nextTarget = i + targetChunk;
            }

            if (GfmTableSyntax.TryMatchFenceOpen(line, out char ch, out int len))
            {
                inFence = true;
                fenceChar = ch;
                fenceLen = len;
            }
            else if (line.TrimStart().StartsWith("<!--", StringComparison.Ordinal) && !line.Contains("-->", StringComparison.Ordinal))
            {
                inHtmlComment = true;
            }

            prevBlank = isBlank;
        }

        if (boundaries[^1] != count)
        {
            boundaries.Add(count);
        }

        return [.. boundaries];
    }

    private static bool IsSafeChunkStart(ReadOnlySpan<char> line)
    {
        if (line.IsEmpty)
        {
            return false;
        }

        char first = line[0];
        // Safe top-level start: column 0 ATX heading, horizontal rule, or top-level prose/HTML comment (not blockquote, list, or indented).
        return first == '#' || (first != ' ' && first != '\t' && first != '>' && first != '-' && first != '*' && first != '+' && !char.IsAsciiDigit(first));
    }

    private void ResolveCodeBlocks(
        string markdown,
        List<MarkdownBlock> blocks,
        List<MarkdownBlockScanner.CodeBlockJob> jobs,
        SpanSlabArena mainArena)
    {
        int jobCount = jobs.Count;
        if (jobCount == 0)
        {
            return;
        }

        if (jobCount < ParallelCodeBlockThreshold || Environment.ProcessorCount <= 1)
        {
            for (int i = 0; i < jobCount; i++)
            {
                MarkdownBlockScanner.CodeBlockJob job = jobs[i];
                blocks[job.BlockIndex] = _codeBlocks.ParseFromSlices(
                    markdown,
                    job.LineSlices,
                    job.Info,
                    mainArena,
                    job.BlockquoteDepth,
                    job.SourceOffset,
                    job.SourceLine);
            }

            return;
        }

        MarkdownBlock.CodeFence[] results = new MarkdownBlock.CodeFence[jobCount];
        Parallel.For(
            0,
            jobCount,
            () => new SpanSlabArena(initialSlabSize: 512),
            (i, _, threadArena) =>
            {
                MarkdownBlockScanner.CodeBlockJob job = jobs[i];
                results[i] = _codeBlocks.ParseFromSlices(
                    markdown,
                    job.LineSlices,
                    job.Info,
                    threadArena,
                    job.BlockquoteDepth,
                    job.SourceOffset,
                    job.SourceLine);
                return threadArena;
            },
            static _ => { });

        for (int i = 0; i < jobCount; i++)
        {
            blocks[jobs[i].BlockIndex] = results[i];
        }
    }

    private readonly struct SectionResult
    {
        public SectionResult(List<MarkdownBlock> blocks, IReadOnlyList<DocumentLink> links)
        {
            Blocks = blocks;
            Links = links;
        }

        public List<MarkdownBlock> Blocks { get; }

        public IReadOnlyList<DocumentLink> Links { get; }
    }
}
