using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using EscMark.Html.Abstractions;
using EscMark.Html.Abstractions.Scanning;
using EscMark.Markdown.Abstractions.Layout.Regions;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Parsing.Extensions;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Parsing.Extensions;
using EscMark.Markdown.Parsing.Html;
using EscMark.Markdown.Styling;
using EscMark.Markdown.Tables;

namespace EscMark.Markdown.Parsing;

/// <summary>
/// Single-pass zero-allocation CommonMark and GFM block scanner producing width-independent <see cref="MarkdownBlock"/> entries
/// and deferred code-block highlighting jobs directly from raw source offsets.
/// </summary>
internal sealed class MarkdownBlockScanner
{
    private readonly string _source;
    private readonly ReadOnlyMemory<char> _sourceMem;
    private readonly MarkdownInlineParser _inlines;
    private readonly IHtmlParser _htmlParser;
    private readonly HtmlInlineStyleMapper _htmlStyles;
    private readonly SpanSlabArena _arena;
    private readonly HashSet<int>? _refDefLines;
    private readonly List<MarkdownBlock> _blocks;
    private readonly List<CodeBlockJob> _codeJobs;
    private readonly HtmlBlockProjector _htmlProjector;
    private readonly List<(int Start, int Length)> _scratchSlices = new(32);
    private readonly List<ListLevel> _listStack = new(8);
    private readonly List<InlineImageEntry> _scratchImages = [];
    private int _nextDetailsId;
    private AlertKind? _activeCalloutKind;
    private int _activeCalloutDepth;

    public MarkdownBlockScanner(
        string source,
        MarkdownInlineParser inlines,
        IHtmlParser htmlParser,
        HtmlInlineStyleMapper htmlStyles,
        SpanSlabArena arena,
        HashSet<int>? refDefLines,
        List<MarkdownBlock> blocks,
        List<CodeBlockJob> codeJobs,
        CodeBlockParser? codeBlocks = null)
    {
        _source = source;
        _sourceMem = source.AsMemory();
        _inlines = inlines;
        _htmlParser = htmlParser;
        _htmlStyles = htmlStyles;
        _arena = arena;
        _refDefLines = refDefLines;
        _blocks = blocks;
        _codeJobs = codeJobs;
        _htmlProjector = new HtmlBlockProjector(_htmlParser, _htmlStyles, _sourceMem, _inlines, _arena, _blocks, AllocateDetailsId, codeBlocks);
    }

    private DetailsSectionId AllocateDetailsId() => new(_nextDetailsId++);

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void Scan()
    {
        List<LineInfo> lines = SplitLineBounds(_source.AsSpan());
        ScanRange(lines, 0, lines.Count);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void ScanRange(List<LineInfo> lines, int startLine, int endLine)
    {
        ReadOnlySpan<char> src = _source.AsSpan();
        int i = startLine;
        int count = endLine;

        while (i < count)
        {
            if (_refDefLines is not null && _refDefLines.Contains(i))
            {
                i++;
                continue;
            }

            LineInfo raw = lines[i];
            StripBlockquotePrefix(src, raw.Start, raw.Length, out int bqDepth, out int contentStart, out int contentLen);
            ReadOnlySpan<char> content = src.Slice(contentStart, contentLen);

            if (_activeCalloutKind is { } openKind && bqDepth < _activeCalloutDepth)
            {
                _blocks.Add(new MarkdownBlock.CalloutEnd
                {
                    Kind = openKind,
                    BlockquoteDepth = Math.Max(0, _activeCalloutDepth - 1),
                    SourceOffset = raw.Start,
                    SourceLine = i + 1,
                });
                _activeCalloutKind = null;
                _activeCalloutDepth = 0;
            }

            if (content.IsWhiteSpace())
            {
                i++;
                continue;
            }

            // Reset list stack when blockquote depth changes.
            if (_listStack.Count > 0 && _listStack[0].BlockquoteDepth != bqDepth)
            {
                _listStack.Clear();
            }

            int leadingSpaces = CountLeadingSpaces(content);
            ReadOnlySpan<char> trimmedStart = content[leadingSpaces..];

            // 0. GitHub Alert callout (> [!NOTE], [!TIP], [!IMPORTANT], [!WARNING], [!CAUTION])
            if (bqDepth > 0 && _activeCalloutKind is null && TryMatchAlertMarker(trimmedStart, out AlertKind alertKind))
            {
                _listStack.Clear();
                EnsureBlockSpacing(bqDepth, raw.Start);
                _activeCalloutKind = alertKind;
                _activeCalloutDepth = bqDepth;
                _blocks.Add(new MarkdownBlock.CalloutStart
                {
                    Kind = alertKind,
                    BlockquoteDepth = bqDepth,
                    SourceOffset = raw.Start,
                    SourceLine = i + 1,
                });
                _blocks.Add(new MarkdownBlock.StyledText
                {
                    Spans = _arena.Single(new StyledSpan(MarkdownStyles.AlertTitle(alertKind), MarkdownStyles.ForAlertKind(alertKind))),
                    ListMarkerWidth = 0,
                    BlockquoteDepth = bqDepth,
                    SourceOffset = raw.Start,
                    SourceLine = i + 1,
                });
                i++;
                continue;
            }

            // 1. Display math block ($$ ... $$)
            if (leadingSpaces <= 3 && trimmedStart.StartsWith("$$", StringComparison.Ordinal))
            {
                _listStack.Clear();
                EnsureBlockSpacing(bqDepth, raw.Start);
                i = ParseDisplayMathBlock(src, lines, i, count, bqDepth, contentStart + leadingSpaces, contentStart + contentLen, raw.Start);
                continue;
            }

            // 1b. Fenced code block (``` or ~~~)
            if (TryMatchFenceOpen(trimmedStart, leadingSpaces, out char fenceChar, out int fenceLen, out int infoStartRel))
            {
                if (_listStack.Count > 0 && leadingSpaces < _listStack[^1].ContentIndent)
                {
                    TrimListStack(leadingSpaces);
                }

                EnsureBlockSpacing(bqDepth, raw.Start);
                i = ParseFencedCodeBlock(src, lines, i, count, bqDepth, leadingSpaces, fenceChar, fenceLen, contentStart + leadingSpaces + infoStartRel, contentStart + contentLen, raw.Start);
                continue;
            }

            // 2. Thematic break (---, ***, ___): check before list markers so "* * *" or "- - -" is a rule
            if (leadingSpaces <= 3 && IsThematicBreak(trimmedStart))
            {
                _listStack.Clear();
                EnsureBlockSpacing(bqDepth, raw.Start);
                _blocks.Add(new MarkdownBlock.HorizontalRule
                {
                    BlockquoteDepth = bqDepth,
                    SourceOffset = raw.Start,
                    SourceLine = i + 1,
                });
                i++;
                continue;
            }

            // 3. ATX Heading (# .. ######)
            if (leadingSpaces <= 3 && TryMatchAtxHeading(trimmedStart, out byte headingLevel, out int textRelStart, out int textRelLen))
            {
                _listStack.Clear();
                EnsureBlockSpacing(bqDepth, raw.Start);
                int headingTextStart = contentStart + leadingSpaces + textRelStart;
                int mark = _arena.Begin();
                _scratchImages.Clear();
                _inlines.ParseSlice(headingTextStart, textRelLen, MarkdownStyles.ForHeadingLevel(headingLevel), linkTarget: null, _arena, ref mark, _scratchImages, headingLevel);
                _blocks.Add(new MarkdownBlock.Heading
                {
                    Spans = _arena.Commit(mark),
                    Level = headingLevel,
                    InlineImages = _scratchImages.Count > 0 ? [.. _scratchImages] : [],
                    BlockquoteDepth = bqDepth,
                    SourceOffset = raw.Start,
                    SourceLine = i + 1,
                });
                i++;
                continue;
            }

            // 4. HTML block
            if (leadingSpaces <= 3
                && (_htmlParser.BlockScanner.TryDetectBlockStart(trimmedStart, out HtmlBlockBoundary htmlBoundary)
                    || TryDetectMultiLineLinkedMedia(src, lines, i, count, bqDepth, trimmedStart, out htmlBoundary)))
            {
                _listStack.Clear();
                EnsureBlockSpacing(bqDepth, raw.Start);
                i = ParseHtmlBlock(src, lines, i, count, bqDepth, htmlBoundary);
                continue;
            }

            // 5. GFM Pipe Table
            if (leadingSpaces <= 3 && i + 1 < count && content.Contains('|') && IsNextLineTableDelimiter(src, lines[i + 1], bqDepth))
            {
                _listStack.Clear();
                EnsureBlockSpacing(bqDepth, raw.Start);
                i = ParseTableBlock(src, lines, i, count, bqDepth, raw.Start);
                continue;
            }

            // 6. List item (unordered or ordered, including nested lists and GFM task lists)
            if (TryMatchListMarker(content, leadingSpaces, out bool isOrdered, out int orderedStart, out int markerContentRel))
            {
                int listDepth = ResolveListDepth(bqDepth, leadingSpaces, isOrdered, orderedStart, out int ordinal);
                if (listDepth == 0 && _listStack.Count == 1 && _listStack[0].ItemCount == 1)
                {
                    EnsureBlockSpacing(bqDepth, raw.Start);
                }

                i = ParseListItem(src, lines, i, count, bqDepth, listDepth, isOrdered, ordinal, contentStart, contentStart + markerContentRel, contentStart + contentLen, raw.Start);
                continue;
            }

            // 7. Indented code block (4+ spaces when not continuing a list item)
            if (leadingSpaces >= 4 && _listStack.Count == 0)
            {
                EnsureBlockSpacing(bqDepth, raw.Start);
                i = ParseIndentedCodeBlock(src, lines, i, count, bqDepth, raw.Start);
                continue;
            }

            // 8. Paragraph (or Setext heading, or standalone/linked image)
            if (_listStack.Count > 0 && leadingSpaces < _listStack[^1].ContentIndent)
            {
                TrimListStack(leadingSpaces);
            }

            EnsureBlockSpacing(bqDepth, raw.Start);
            i = ParseParagraphOrSetext(src, lines, i, count, bqDepth, prefix: null, listMarkerWidth: 0);
        }

        if (_activeCalloutKind is { } trailingCallout)
        {
            _blocks.Add(new MarkdownBlock.CalloutEnd
            {
                Kind = trailingCallout,
                BlockquoteDepth = Math.Max(0, _activeCalloutDepth - 1),
                SourceOffset = lines.Count > 0 ? lines[Math.Min(endLine, lines.Count) - 1].Start : 0,
                SourceLine = endLine,
            });
            _activeCalloutKind = null;
            _activeCalloutDepth = 0;
        }

        while (_blocks.Count > 0 && _blocks[^1] is MarkdownBlock.BlankLine)
        {
            _blocks.RemoveAt(_blocks.Count - 1);
        }
    }

    private int ParseDisplayMathBlock(
        ReadOnlySpan<char> src,
        List<LineInfo> lines,
        int startLine,
        int endLimit,
        int bqDepth,
        int openerStart,
        int lineEnd,
        int sourceOffset)
    {
        ReadOnlySpan<char> rest = src[(openerStart + 2)..lineEnd].Trim();
        if (rest.Length >= 2 && rest.EndsWith("$$", StringComparison.Ordinal))
        {
            string singleExpr = rest[..^2].Trim().ToString();
            EmitDisplayMathBlock(singleExpr, bqDepth, sourceOffset, startLine + 1);
            return startLine + 1;
        }

        System.Text.StringBuilder sb = new();
        if (!rest.IsEmpty)
        {
            sb.Append(rest);
        }

        int i = startLine + 1;
        while (i < endLimit)
        {
            LineInfo ln = lines[i];
            StripBlockquotePrefix(src, ln.Start, ln.Length, out int lineBq, out int cs, out int cl);
            if (lineBq < bqDepth)
            {
                break;
            }

            ReadOnlySpan<char> content = src.Slice(cs, cl);
            ReadOnlySpan<char> trimmed = content.Trim();
            if (trimmed.StartsWith("$$", StringComparison.Ordinal))
            {
                i++;
                break;
            }

            if (sb.Length > 0)
            {
                sb.Append('\n');
            }

            sb.Append(content);
            i++;
        }

        EmitDisplayMathBlock(sb.ToString(), bqDepth, sourceOffset, startLine + 1);
        return i;
    }

    private void EmitDisplayMathBlock(string rawTex, int bqDepth, int sourceOffset, int sourceLine)
    {
        string[] texLines = rawTex.Length == 0 ? [] : rawTex.Split('\n');
        StyledTextRow[] fallback = new StyledTextRow[texLines.Length];
        TextStyle mathStyle = new(ColorSlot.AccentCyan, ColorSlot.Surface);
        for (int i = 0; i < texLines.Length; i++)
        {
            fallback[i] = new StyledTextRow
            {
                Spans = _arena.Single(new StyledSpan(texLines[i], mathStyle)),
            };
        }

        _blocks.Add(new MarkdownBlock.Diagram
        {
            Kind = DiagramBlockKind.MathDisplay,
            LanguageLabel = "math",
            RawSource = rawTex,
            FallbackLines = fallback,
            BlockquoteDepth = bqDepth,
            SourceOffset = sourceOffset,
            SourceLine = sourceLine,
        });
    }

    private static bool TryMatchAlertMarker(ReadOnlySpan<char> trimmed, out AlertKind kind)
    {
        kind = AlertKind.Note;
        if (trimmed.Length < 6 || trimmed[0] != '[' || trimmed[1] != '!')
        {
            return false;
        }

        int close = trimmed.IndexOf(']');
        if (close <= 2 || close != trimmed.TrimEnd().Length - 1)
        {
            return false;
        }

        ReadOnlySpan<char> label = trimmed.Slice(2, close - 2);
        if (label.Equals("NOTE", StringComparison.OrdinalIgnoreCase))
        {
            kind = AlertKind.Note;
            return true;
        }

        if (label.Equals("TIP", StringComparison.OrdinalIgnoreCase))
        {
            kind = AlertKind.Tip;
            return true;
        }

        if (label.Equals("IMPORTANT", StringComparison.OrdinalIgnoreCase))
        {
            kind = AlertKind.Important;
            return true;
        }

        if (label.Equals("WARNING", StringComparison.OrdinalIgnoreCase))
        {
            kind = AlertKind.Warning;
            return true;
        }

        if (label.Equals("CAUTION", StringComparison.OrdinalIgnoreCase))
        {
            kind = AlertKind.Caution;
            return true;
        }

        return false;
    }

    private int ParseFencedCodeBlock(
        ReadOnlySpan<char> src,
        List<LineInfo> lines,
        int startLine,
        int endLimit,
        int bqDepth,
        int fenceIndent,
        char fenceChar,
        int fenceLen,
        int infoStart,
        int infoEnd,
        int sourceOffset)
    {
        string info = infoEnd > infoStart ? src[infoStart..infoEnd].Trim().ToString() : string.Empty;
        _scratchSlices.Clear();
        int i = startLine + 1;
        int count = endLimit;

        while (i < count)
        {
            LineInfo ln = lines[i];
            StripBlockquotePrefix(src, ln.Start, ln.Length, out int lineBq, out int cs, out int cl);
            if (lineBq < bqDepth)
            {
                break;
            }

            ReadOnlySpan<char> content = src.Slice(cs, cl);
            if (GfmTableSyntax.IsFenceClose(content, fenceChar, fenceLen))
            {
                i++;
                break;
            }

            int strip = Math.Min(fenceIndent, CountLeadingSpaces(content));
            _scratchSlices.Add((cs + strip, cl - strip));
            i++;
        }

        int blockIdx = _blocks.Count;
        // Placeholder replaced when code blocks are finalized (sequentially or in parallel).
        _blocks.Add(new MarkdownBlock.CodeFence
        {
            LanguageLabel = string.Empty,
            RawCode = string.Empty,
            Lines = ReadOnlyMemory<StyledTextRow>.Empty,
            BlockquoteDepth = bqDepth,
            SourceOffset = sourceOffset,
            SourceLine = startLine + 1,
        });
        _codeJobs.Add(new CodeBlockJob(
            blockIdx,
            _scratchSlices.ToArray(),
            info,
            bqDepth,
            sourceOffset,
            startLine + 1));
        return i;
    }

    private int ParseIndentedCodeBlock(
        ReadOnlySpan<char> src,
        List<LineInfo> lines,
        int startLine,
        int endLimit,
        int bqDepth,
        int sourceOffset)
    {
        _scratchSlices.Clear();
        int i = startLine;
        int count = endLimit;

        while (i < count)
        {
            LineInfo ln = lines[i];
            StripBlockquotePrefix(src, ln.Start, ln.Length, out int lineBq, out int cs, out int cl);
            if (lineBq != bqDepth)
            {
                break;
            }

            ReadOnlySpan<char> content = src.Slice(cs, cl);
            if (content.IsWhiteSpace())
            {
                _scratchSlices.Add((cs, 0));
                i++;
                continue;
            }

            int spaces = CountLeadingSpaces(content);
            if (spaces < 4)
            {
                break;
            }

            _scratchSlices.Add((cs + 4, cl - 4));
            i++;
        }

        while (_scratchSlices.Count > 0 && _scratchSlices[^1].Length == 0)
        {
            _scratchSlices.RemoveAt(_scratchSlices.Count - 1);
        }

        int blockIdx = _blocks.Count;
        _blocks.Add(new MarkdownBlock.CodeFence
        {
            LanguageLabel = string.Empty,
            RawCode = string.Empty,
            Lines = ReadOnlyMemory<StyledTextRow>.Empty,
            BlockquoteDepth = bqDepth,
            SourceOffset = sourceOffset,
            SourceLine = startLine + 1,
        });
        _codeJobs.Add(new CodeBlockJob(
            blockIdx,
            _scratchSlices.ToArray(),
            string.Empty,
            bqDepth,
            sourceOffset,
            startLine + 1));
        return i;
    }

    private int ParseHtmlBlock(
        ReadOnlySpan<char> src,
        List<LineInfo> lines,
        int startLine,
        int endLimit,
        int bqDepth,
        HtmlBlockBoundary boundary)
    {
        int i = startLine;
        int count = endLimit;
        StripBlockquotePrefix(src, lines[startLine].Start, lines[startLine].Length, out _, out int firstCs, out int firstCl);
        bool trackContainer = boundary.MultiLineContainerTag is not null;
        ReadOnlySpan<char> containerTag = trackContainer ? boundary.MultiLineContainerTag.AsSpan() : ReadOnlySpan<char>.Empty;

        int containerDepth = 0;
        int blockStartOffset = firstCs;
        int blockEndOffset = firstCs + firstCl;
        int maxLines = Math.Min(count, startLine + 4000);

        while (i < maxLines)
        {
            LineInfo ln = lines[i];
            StripBlockquotePrefix(src, ln.Start, ln.Length, out int lineBq, out int cs, out int cl);
            if (lineBq < bqDepth)
            {
                break;
            }

            ReadOnlySpan<char> content = src.Slice(cs, cl);
            if (!trackContainer && boundary.EndKind == HtmlBlockEndKind.BlankLine && i > startLine && content.IsWhiteSpace())
            {
                break;
            }

            blockEndOffset = cs + cl;

            if (trackContainer)
            {
                containerDepth = _htmlParser.BlockScanner.UpdateContainerDepth(content, containerTag, containerDepth);
                i++;
                if (containerDepth <= 0)
                {
                    break;
                }

                continue;
            }

            i++;
            if (_htmlParser.BlockScanner.IsBlockEndLine(content, boundary.EndKind))
            {
                break;
            }
        }

        // Handle <details> blocks that contain nested Markdown (code fences, pipe tables, lists, blank-line paragraphs).
        if (bqDepth == 0
            && string.Equals(boundary.MultiLineContainerTag, "details", StringComparison.OrdinalIgnoreCase)
            && TryParseDetailsWithMarkdownBody(src, lines, startLine, i, bqDepth))
        {
            return i;
        }

        if (bqDepth == 0)
        {
            _htmlProjector.ProjectBlock(blockStartOffset, Math.Max(0, blockEndOffset - blockStartOffset), bqDepth, startLine + 1);
        }
        else
        {
            var sb = new System.Text.StringBuilder();
            for (int l = startLine; l < i; l++)
            {
                StripBlockquotePrefix(src, lines[l].Start, lines[l].Length, out _, out int lcs, out int lcl);
                if (sb.Length > 0)
                {
                    sb.Append('\n');
                }

                sb.Append(src.Slice(lcs, lcl));
            }

            string joined = sb.ToString();
            var bqProjector = new HtmlBlockProjector(_htmlParser, _htmlStyles, joined.AsMemory(), _inlines, _arena, _blocks, AllocateDetailsId);
            bqProjector.ProjectBlock(0, joined.Length, bqDepth, startLine + 1);
        }

        return i;
    }

    private static bool TryDetectMultiLineLinkedMedia(
        ReadOnlySpan<char> src,
        List<LineInfo> lines,
        int startLine,
        int endLimit,
        int bqDepth,
        ReadOnlySpan<char> trimmedStart,
        out HtmlBlockBoundary boundary)
    {
        boundary = default;
        if (trimmedStart.Length < 3
            || trimmedStart[0] != '<'
            || (trimmedStart[1] != 'a' && trimmedStart[1] != 'A')
            || (!char.IsWhiteSpace(trimmedStart[2]) && trimmedStart[2] != '>'))
        {
            return false;
        }

        if (trimmedStart.Contains("</a>", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        int lookaheadEnd = Math.Min(endLimit, startLine + 5);
        for (int l = startLine + 1; l < lookaheadEnd; l++)
        {
            StripBlockquotePrefix(src, lines[l].Start, lines[l].Length, out int lineBq, out int cs, out int cl);
            if (lineBq != bqDepth)
            {
                return false;
            }

            ReadOnlySpan<char> nextTrimmed = src.Slice(cs, cl).Trim();
            if (nextTrimmed.IsEmpty)
            {
                continue;
            }

            if (nextTrimmed.StartsWith("<picture", StringComparison.OrdinalIgnoreCase)
                || nextTrimmed.StartsWith("<img", StringComparison.OrdinalIgnoreCase))
            {
                boundary = new HtmlBlockBoundary
                {
                    EndKind = HtmlBlockEndKind.BlankLine,
                    MultiLineContainerTag = "a",
                };
                return true;
            }

            return false;
        }

        return false;
    }

    private bool TryParseDetailsWithMarkdownBody(
        ReadOnlySpan<char> src,
        List<LineInfo> lines,
        int startLine,
        int endLine,
        int bqDepth)
    {
        if (endLine - startLine < 3)
        {
            return false;
        }

        int summaryLine = -1;
        bool hasFenceOrTable = false;
        for (int l = startLine; l < endLine; l++)
        {
            ReadOnlySpan<char> ln = src.Slice(lines[l].Start, lines[l].Length).TrimStart();
            if (summaryLine < 0 && ln.StartsWith("<summary", StringComparison.OrdinalIgnoreCase))
            {
                summaryLine = l;
            }

            if (ln.StartsWith("```", StringComparison.Ordinal)
                || ln.StartsWith("~~~", StringComparison.Ordinal)
                || ln.StartsWith("| ", StringComparison.Ordinal))
            {
                hasFenceOrTable = true;
            }
        }

        if (!hasFenceOrTable || summaryLine < 0)
        {
            return false;
        }

        ReadOnlySpan<char> openLine = src.Slice(lines[startLine].Start, lines[startLine].Length);
        bool isOpen = openLine.Contains(" open", StringComparison.OrdinalIgnoreCase)
            || openLine.Contains("\topen", StringComparison.OrdinalIgnoreCase);

        int summaryEndLine = summaryLine;
        while (summaryEndLine < endLine && !src.Slice(lines[summaryEndLine].Start, lines[summaryEndLine].Length).Contains("</summary>", StringComparison.OrdinalIgnoreCase))
        {
            summaryEndLine++;
        }

        int bodyStartLine = Math.Min(endLine, summaryEndLine + 1);
        int bodyEndLine = endLine;
        while (bodyEndLine > bodyStartLine)
        {
            ReadOnlySpan<char> tail = src.Slice(lines[bodyEndLine - 1].Start, lines[bodyEndLine - 1].Length).Trim();
            if (tail.Equals("</details>", StringComparison.OrdinalIgnoreCase))
            {
                bodyEndLine--;
                break;
            }

            if (tail.IsEmpty)
            {
                bodyEndLine--;
                continue;
            }

            break;
        }

        // Extract summary inner text.
        int sumStartOff = lines[summaryLine].Start;
        int sumEndOff = lines[Math.Min(summaryEndLine, endLine - 1)].Start + lines[Math.Min(summaryEndLine, endLine - 1)].Length;
        ReadOnlySpan<char> sumSlice = src[sumStartOff..sumEndOff];
        int gt = sumSlice.IndexOf('>');
        int closeIdx = sumSlice.LastIndexOf("</summary>", StringComparison.OrdinalIgnoreCase);
        int innerStart = gt >= 0 ? sumStartOff + gt + 1 : sumStartOff;
        int innerLen = closeIdx > gt && gt >= 0 ? closeIdx - (gt + 1) : Math.Max(0, sumEndOff - innerStart);

        int sumMark = _arena.Begin();
        _scratchImages.Clear();
        TextStyle summaryStyle = new(ColorSlot.ForegroundBright, Flags: TextStyleFlags.Bold);
        if (innerLen > 0)
        {
            _inlines.ParseSlice(innerStart, innerLen, summaryStyle, linkTarget: null, _arena, ref sumMark, _scratchImages);
        }

        ReadOnlyMemory<StyledSpan> sumSpans = _arena.Commit(sumMark);
        if (sumSpans.IsEmpty)
        {
            sumSpans = _arena.Single(new StyledSpan("Details", summaryStyle));
        }

        DetailsSectionId sectionId = AllocateDetailsId();
        _blocks.Add(new MarkdownBlock.DetailsStart
        {
            Id = sectionId,
            SummarySpans = sumSpans,
            IsInitiallyOpen = isOpen,
            InlineImages = _scratchImages.Count > 0 ? [.. _scratchImages] : [],
            BlockquoteDepth = bqDepth,
            SourceOffset = lines[startLine].Start,
            SourceLine = startLine + 1,
        });

        ScanRange(lines, bodyStartLine, bodyEndLine);

        _blocks.Add(new MarkdownBlock.DetailsEnd
        {
            Id = sectionId,
            BlockquoteDepth = bqDepth,
            SourceOffset = lines[Math.Min(bodyEndLine, lines.Count - 1)].Start,
            SourceLine = bodyEndLine + 1,
        });
        return true;
    }

    private int ParseTableBlock(
        ReadOnlySpan<char> src,
        List<LineInfo> lines,
        int startLine,
        int endLimit,
        int bqDepth,
        int sourceOffset)
    {
        _scratchSlices.Clear();
        int i = startLine;
        int count = endLimit;

        while (i < count)
        {
            LineInfo ln = lines[i];
            StripBlockquotePrefix(src, ln.Start, ln.Length, out int lineBq, out int cs, out int cl);
            if (lineBq != bqDepth)
            {
                break;
            }

            ReadOnlySpan<char> content = src.Slice(cs, cl);
            if (i >= startLine + 2 && (content.IsWhiteSpace() || !content.Contains('|') || GfmTableSyntax.IsDelimiterRow(content)))
            {
                break;
            }

            _scratchSlices.Add((cs, cl));
            i++;
        }

        _blocks.Add(TableBlockParser.Parse(
            _source,
            CollectionsMarshal.AsSpan(_scratchSlices),
            _inlines,
            _arena,
            bqDepth,
            sourceOffset,
            startLine + 1));
        return i;
    }

    private int ParseListItem(
        ReadOnlySpan<char> src,
        List<LineInfo> lines,
        int startLine,
        int endLimit,
        int bqDepth,
        int listDepth,
        bool isOrdered,
        int ordinal,
        int lineContentStart,
        int textStart,
        int textEnd,
        int sourceOffset)
    {
        string indent = listDepth > 0 ? GetSpaces(listDepth * 2) : string.Empty;
        string bulletText = isOrdered ? $"{indent}{ordinal}. " : $"{indent}• ";
        int listMarkerWidth = bulletText.Length;

        int mark = _arena.Begin();
        _arena.Add(new StyledSpan(bulletText, MarkdownStyles.ListMarker), ref mark);
        _scratchImages.Clear();
        TaskCheckboxMetadata? taskCheckbox = null;

        // Check for GFM task list item: [ ] or [x] or [X] followed by space
        ReadOnlySpan<char> rest = src[textStart..textEnd];
        if (rest.Length >= 4 && rest[0] == '[' && rest[2] == ']' && rest[1] is ' ' or 'x' or 'X' && rest[3] == ' ')
        {
            bool isChecked = rest[1] is 'x' or 'X';
            int bracketContentOffset = (textStart + 1) - lineContentStart;
            taskCheckbox = new TaskCheckboxMetadata
            {
                SourceLine = startLine + 1,
                BracketContentOffset = bracketContentOffset,
                IsChecked = isChecked,
                MarkerStartColumn = listMarkerWidth,
            };
            _arena.Add(isChecked
                ? new StyledSpan("[\u2713] ", MarkdownStyles.CheckedTask)
                : new StyledSpan("[ ] ", MarkdownStyles.UncheckedTask), ref mark);
            textStart += 4;
        }

        int i = startLine;
        int count = endLimit;
        int curStart = textStart;
        int curEnd = textEnd;

        while (true)
        {
            ReadOnlySpan<char> lineText = src[curStart..curEnd];
            bool hardBreak = TryStripHardBreak(lineText, out int cleanLen);
            int trimmedStart = curStart;
            int trimmedLen = cleanLen;
            while (trimmedLen > 0 && trimmedStart < curEnd && !hardBreak && src[trimmedStart + trimmedLen - 1] == ' ')
            {
                trimmedLen--;
            }

            if (trimmedLen > 0)
            {
                _inlines.ParseSlice(trimmedStart, trimmedLen, TextStyle.Default, linkTarget: null, _arena, ref mark, _scratchImages);
            }

            if (hardBreak)
            {
                _blocks.Add(new MarkdownBlock.StyledText
                {
                    Spans = _arena.Commit(mark),
                    BlockquoteDepth = bqDepth,
                    ListMarkerWidth = listMarkerWidth,
                    InlineImages = _scratchImages.Count > 0 ? [.. _scratchImages] : [],
                    TaskCheckbox = taskCheckbox,
                    SourceOffset = sourceOffset,
                    SourceLine = i + 1,
                });
                _scratchImages.Clear();
                taskCheckbox = null;
                mark = _arena.Begin();
                _arena.Add(new StyledSpan(GetSpaces(listMarkerWidth), TextStyle.Default), ref mark);
            }

            i++;
            if (i >= count)
            {
                break;
            }

            if (_refDefLines is not null && _refDefLines.Contains(i))
            {
                break;
            }

            LineInfo nextRaw = lines[i];
            StripBlockquotePrefix(src, nextRaw.Start, nextRaw.Length, out int nextBq, out int ncs, out int ncl);
            if (nextBq != bqDepth)
            {
                break;
            }

            ReadOnlySpan<char> nextContent = src.Slice(ncs, ncl);
            if (nextContent.IsWhiteSpace())
            {
                break;
            }

            int nextLead = CountLeadingSpaces(nextContent);
            ReadOnlySpan<char> nextTrimmed = nextContent[nextLead..];
            if (IsBlockInterrupt(nextContent, nextLead, nextTrimmed, src, lines, i, bqDepth))
            {
                break;
            }

            // If a continuation line is a standalone image, flush the item text and emit the image block.
            if (TryParseStandaloneImage(src, ncs + nextLead, ncl - nextLead, bqDepth, nextRaw.Start, i + 1, out MarkdownBlock.Image? contImage)
                && contImage is not null)
            {
                _blocks.Add(new MarkdownBlock.StyledText
                {
                    Spans = _arena.Commit(mark),
                    BlockquoteDepth = bqDepth,
                    ListMarkerWidth = listMarkerWidth,
                    InlineImages = _scratchImages.Count > 0 ? [.. _scratchImages] : [],
                    TaskCheckbox = taskCheckbox,
                    SourceOffset = sourceOffset,
                    SourceLine = startLine + 1,
                });
                _scratchImages.Clear();
                _blocks.Add(contImage);
                return i + 1;
            }

            if (!hardBreak)
            {
                _arena.Add(new StyledSpan(" ", TextStyle.Default, source: new SourceRange(curEnd, 1)), ref mark);
            }

            curStart = ncs + nextLead;
            curEnd = ncs + ncl;
        }

        _blocks.Add(new MarkdownBlock.StyledText
        {
            Spans = _arena.Commit(mark),
            BlockquoteDepth = bqDepth,
            ListMarkerWidth = listMarkerWidth,
            InlineImages = _scratchImages.Count > 0 ? [.. _scratchImages] : [],
            TaskCheckbox = taskCheckbox,
            SourceOffset = sourceOffset,
            SourceLine = startLine + 1,
        });
        return i;
    }

    private int ParseParagraphOrSetext(
        ReadOnlySpan<char> src,
        List<LineInfo> lines,
        int startLine,
        int endLimit,
        int bqDepth,
        StyledSpan? prefix,
        int listMarkerWidth)
    {
        _scratchSlices.Clear();
        int i = startLine;
        int count = endLimit;
        byte setextLevel = 0;
        int firstOffset = lines[startLine].Start;

        while (i < count)
        {
            if (i > startLine && _refDefLines is not null && _refDefLines.Contains(i))
            {
                break;
            }

            LineInfo ln = lines[i];
            StripBlockquotePrefix(src, ln.Start, ln.Length, out int lineBq, out int cs, out int cl);
            if (lineBq != bqDepth)
            {
                break;
            }

            ReadOnlySpan<char> content = src.Slice(cs, cl);
            if (content.IsWhiteSpace())
            {
                break;
            }

            int lead = CountLeadingSpaces(content);
            ReadOnlySpan<char> trimmed = content[lead..];

            if (i > startLine)
            {
                if (lead <= 3 && TryMatchSetextUnderline(trimmed, out byte level))
                {
                    setextLevel = level;
                    i++;
                    break;
                }

                if (IsBlockInterrupt(content, lead, trimmed, src, lines, i, bqDepth))
                {
                    break;
                }
            }

            _scratchSlices.Add((cs + lead, cl - lead));
            i++;
        }

        if (_scratchSlices.Count == 0)
        {
            return Math.Max(i, startLine + 1);
        }

        // Standalone image or linked image paragraph: ![alt](url) or [![alt](img)](link)
        if (setextLevel == 0 && prefix is null && _scratchSlices.Count == 1
            && TryParseStandaloneImage(src, _scratchSlices[0].Start, _scratchSlices[0].Length, bqDepth, firstOffset, startLine + 1, out MarkdownBlock.Image? imageBlock)
            && imageBlock is not null)
        {
            _blocks.Add(imageBlock);
            return i;
        }

        // Horizontal Markdown badge/image strip: [![a](img1)](url1) [![b](img2)](url2) ...
        if (setextLevel == 0 && prefix is null
            && TryParseMarkdownImageStrip(src, _scratchSlices, bqDepth, firstOffset, startLine + 1, out MarkdownBlock.ImageStrip? stripBlock)
            && stripBlock is not null)
        {
            _blocks.Add(stripBlock);
            return i;
        }

        if (setextLevel > 0)
        {
            int hMark = _arena.Begin();
            _scratchImages.Clear();
            TextStyle hStyle = MarkdownStyles.ForHeadingLevel(setextLevel);
            for (int r = 0; r < _scratchSlices.Count; r++)
            {
                if (r > 0)
                {
                    _arena.Add(new StyledSpan(" ", hStyle), ref hMark);
                }

                (int s, int l) = _scratchSlices[r];
                _inlines.ParseSlice(s, TrimEndSpaces(src, s, l), hStyle, linkTarget: null, _arena, ref hMark, _scratchImages);
            }

            _blocks.Add(new MarkdownBlock.Heading
            {
                Spans = _arena.Commit(hMark),
                Level = setextLevel,
                InlineImages = _scratchImages.Count > 0 ? [.. _scratchImages] : [],
                BlockquoteDepth = bqDepth,
                SourceOffset = firstOffset,
                SourceLine = startLine + 1,
            });
            return i;
        }

        int mark = _arena.Begin();
        _scratchImages.Clear();
        if (prefix is { } pre)
        {
            _arena.Add(in pre, ref mark);
        }

        int emittedHardLines = 0;
        for (int r = 0; r < _scratchSlices.Count; r++)
        {
            (int s, int l) = _scratchSlices[r];
            ReadOnlySpan<char> lineSpan = src.Slice(s, l);
            bool isLast = r == _scratchSlices.Count - 1;
            int cleanLen = l;
            bool hardBreak = !isLast && TryStripHardBreak(lineSpan, out cleanLen);
            int effectiveLen = hardBreak ? cleanLen : TrimEndSpaces(src, s, l);

            if (effectiveLen > 0)
            {
                _inlines.ParseSlice(s, effectiveLen, TextStyle.Default, linkTarget: null, _arena, ref mark, _scratchImages);
            }

            if (hardBreak)
            {
                _blocks.Add(new MarkdownBlock.StyledText
                {
                    Spans = _arena.Commit(mark),
                    BlockquoteDepth = bqDepth,
                    ListMarkerWidth = listMarkerWidth,
                    InlineImages = _scratchImages.Count > 0 ? [.. _scratchImages] : [],
                    SourceOffset = firstOffset,
                    SourceLine = startLine + 1 + emittedHardLines,
                });
                _scratchImages.Clear();
                emittedHardLines++;
                mark = _arena.Begin();
                if (listMarkerWidth > 0)
                {
                    _arena.Add(new StyledSpan(GetSpaces(listMarkerWidth), TextStyle.Default), ref mark);
                }
            }
            else if (!isLast)
            {
                _arena.Add(new StyledSpan(" ", TextStyle.Default, source: new SourceRange(s + l, 1)), ref mark);
            }
        }

        _blocks.Add(new MarkdownBlock.StyledText
        {
            Spans = _arena.Commit(mark),
            BlockquoteDepth = bqDepth,
            ListMarkerWidth = listMarkerWidth,
            InlineImages = _scratchImages.Count > 0 ? [.. _scratchImages] : [],
            SourceOffset = firstOffset,
            SourceLine = startLine + 1 + emittedHardLines,
        });
        return i;
    }

    private bool TryParseStandaloneImage(
        ReadOnlySpan<char> src,
        int start,
        int length,
        int bqDepth,
        int sourceOffset,
        int sourceLine,
        out MarkdownBlock.Image? imageBlock)
    {
        imageBlock = null;
        ReadOnlySpan<char> trimmed = src.Slice(start, length).Trim();
        if (trimmed.Length < 5)
        {
            return false;
        }

        // Case 1: ![alt](url)
        if (trimmed[0] == '!' && trimmed[1] == '[')
        {
            int closeB = MarkdownInlineParser.FindMatchingBracket(trimmed, 2, trimmed.Length);
            if (closeB >= 2 && closeB + 1 < trimmed.Length && trimmed[closeB + 1] == '('
                && _inlines.TryParseInlineDestination(trimmed, closeB + 1, trimmed.Length, out string imgUrl, out int after)
                && after == trimmed.Length
                && imgUrl.Length > 0)
            {
                string alt = _inlines.ExtractPlainLabel(trimmed.Slice(2, closeB - 2));
                imageBlock = new MarkdownBlock.Image
                {
                    Source = imgUrl,
                    AltText = alt,
                    LinkTarget = null,
                    ThemeVisibility = ImageSourceClassifier.Classify(imgUrl),
                    SourceOffset = sourceOffset,
                    SourceLine = sourceLine,
                    BlockquoteDepth = bqDepth,
                };
                return true;
            }

            return false;
        }

        // Case 2: [![alt](imgUrl)](linkUrl)
        if (trimmed[0] == '[' && trimmed.Length >= 8 && trimmed[1] == '!' && trimmed[2] == '[')
        {
            int outerClose = MarkdownInlineParser.FindMatchingBracket(trimmed, 1, trimmed.Length);
            if (outerClose < 5 || outerClose + 1 >= trimmed.Length || trimmed[outerClose + 1] != '(')
            {
                return false;
            }

            if (!_inlines.TryParseInlineDestination(trimmed, outerClose + 1, trimmed.Length, out string outerUrl, out int outerAfter)
                || outerAfter != trimmed.Length)
            {
                return false;
            }

            ReadOnlySpan<char> inner = trimmed.Slice(1, outerClose - 1).Trim();
            if (inner.Length < 5 || inner[0] != '!' || inner[1] != '[')
            {
                return false;
            }

            int innerClose = MarkdownInlineParser.FindMatchingBracket(inner, 2, inner.Length);
            if (innerClose < 2 || innerClose + 1 >= inner.Length || inner[innerClose + 1] != '(')
            {
                return false;
            }

            if (!_inlines.TryParseInlineDestination(inner, innerClose + 1, inner.Length, out string imgUrl, out int innerAfter)
                || innerAfter != inner.Length
                || imgUrl.Length == 0)
            {
                return false;
            }

            string alt = _inlines.ExtractPlainLabel(inner.Slice(2, innerClose - 2));
            string? linkTarget = outerUrl.Length > 0 ? outerUrl : null;
            if (linkTarget is not null)
            {
                _inlines.RegisterLink(alt, linkTarget);
            }

            imageBlock = new MarkdownBlock.Image
            {
                Source = imgUrl,
                AltText = alt,
                LinkTarget = linkTarget,
                ThemeVisibility = ImageSourceClassifier.Classify(imgUrl),
                SourceOffset = sourceOffset,
                SourceLine = sourceLine,
                BlockquoteDepth = bqDepth,
            };
            return true;
        }

        return false;
    }

    private bool TryParseMarkdownImageStrip(
        ReadOnlySpan<char> src,
        List<(int Start, int Length)> slices,
        int bqDepth,
        int sourceOffset,
        int sourceLine,
        out MarkdownBlock.ImageStrip? stripBlock)
    {
        stripBlock = null;
        List<ImageStripItem>? items = null;

        for (int s = 0; s < slices.Count; s++)
        {
            (int sliceStart, int sliceLen) = slices[s];
            ReadOnlySpan<char> line = src.Slice(sliceStart, sliceLen);
            int pos = 0;
            while (pos < line.Length)
            {
                while (pos < line.Length && char.IsWhiteSpace(line[pos]))
                {
                    pos++;
                }

                if (pos >= line.Length)
                {
                    break;
                }

                int tokenOffset = sliceStart + pos;
                if (TryParseInlineImageToken(line, pos, tokenOffset, out ImageStripItem? item, out int nextPos) && item is not null)
                {
                    items ??= [];
                    items.Add(item);
                    pos = nextPos;
                    continue;
                }

                return false;
            }
        }

        if (items is null || items.Count < 2)
        {
            return false;
        }

        for (int idx = 0; idx < items.Count; idx++)
        {
            ImageStripItem item = items[idx];
            if (!string.IsNullOrWhiteSpace(item.LinkTarget))
            {
                _inlines.RegisterLink(item.AltText, item.LinkTarget);
            }
        }

        stripBlock = new MarkdownBlock.ImageStrip
        {
            Items = items,
            Centered = false,
            BlockquoteDepth = bqDepth,
            SourceOffset = sourceOffset,
            SourceLine = sourceLine,
        };
        return true;
    }

    private bool TryParseInlineImageToken(
        ReadOnlySpan<char> line,
        int pos,
        int sourceOffset,
        out ImageStripItem? item,
        out int nextPos)
    {
        item = null;
        nextPos = pos;

        // ![alt](imgUrl)
        if (pos + 4 < line.Length && line[pos] == '!' && line[pos + 1] == '[')
        {
            int closeB = MarkdownInlineParser.FindMatchingBracket(line, pos + 2, line.Length);
            if (closeB >= pos + 2 && closeB + 1 < line.Length && line[closeB + 1] == '('
                && _inlines.TryParseInlineDestination(line, closeB + 1, line.Length, out string imgUrl, out int after)
                && imgUrl.Length > 0)
            {
                item = new ImageStripItem
                {
                    Source = imgUrl,
                    AltText = _inlines.ExtractPlainLabel(line.Slice(pos + 2, closeB - (pos + 2))),
                    LinkTarget = null,
                    ThemeVisibility = ImageSourceClassifier.Classify(imgUrl),
                    SourceOffset = sourceOffset,
                };
                nextPos = after;
                return true;
            }

            return false;
        }

        // [![alt](imgUrl)](linkUrl)
        if (pos + 7 < line.Length && line[pos] == '[' && line[pos + 1] == '!' && line[pos + 2] == '[')
        {
            int outerClose = MarkdownInlineParser.FindMatchingBracket(line, pos + 1, line.Length);
            if (outerClose < pos + 5 || outerClose + 1 >= line.Length || line[outerClose + 1] != '(')
            {
                return false;
            }

            if (!_inlines.TryParseInlineDestination(line, outerClose + 1, line.Length, out string outerUrl, out int outerAfter))
            {
                return false;
            }

            ReadOnlySpan<char> inner = line.Slice(pos + 1, outerClose - (pos + 1)).Trim();
            if (inner.Length < 5 || inner[0] != '!' || inner[1] != '[')
            {
                return false;
            }

            int innerClose = MarkdownInlineParser.FindMatchingBracket(inner, 2, inner.Length);
            if (innerClose < 2 || innerClose + 1 >= inner.Length || inner[innerClose + 1] != '(')
            {
                return false;
            }

            if (!_inlines.TryParseInlineDestination(inner, innerClose + 1, inner.Length, out string imgUrl, out int innerAfter)
                || innerAfter != inner.Length
                || imgUrl.Length == 0)
            {
                return false;
            }

            item = new ImageStripItem
            {
                Source = imgUrl,
                AltText = _inlines.ExtractPlainLabel(inner.Slice(2, innerClose - 2)),
                LinkTarget = outerUrl.Length > 0 ? outerUrl : null,
                ThemeVisibility = ImageSourceClassifier.Classify(imgUrl),
                SourceOffset = sourceOffset,
            };
            nextPos = outerAfter;
            return true;
        }

        return false;
    }

    private int ResolveListDepth(int bqDepth, int leadingSpaces, bool isOrdered, int orderedStart, out int ordinal)
    {
        while (_listStack.Count > 0 && leadingSpaces < _listStack[^1].MarkerIndent)
        {
            _listStack.RemoveAt(_listStack.Count - 1);
        }

        if (_listStack.Count > 0 && leadingSpaces == _listStack[^1].MarkerIndent && _listStack[^1].IsOrdered == isOrdered)
        {
            ListLevel top = _listStack[^1];
            ordinal = top.NextOrdinal;
            _listStack[^1] = top with { NextOrdinal = top.NextOrdinal + 1, ItemCount = top.ItemCount + 1 };
            return _listStack.Count - 1;
        }

        if (_listStack.Count > 0 && leadingSpaces == _listStack[^1].MarkerIndent)
        {
            _listStack.RemoveAt(_listStack.Count - 1);
        }

        ordinal = isOrdered ? orderedStart : 1;
        _listStack.Add(new ListLevel(bqDepth, leadingSpaces, leadingSpaces + 2, isOrdered, ordinal + 1, 1));
        return _listStack.Count - 1;
    }

    private void TrimListStack(int leadingSpaces)
    {
        while (_listStack.Count > 0 && leadingSpaces < _listStack[^1].ContentIndent)
        {
            _listStack.RemoveAt(_listStack.Count - 1);
        }
    }

    private bool IsBlockInterrupt(
        ReadOnlySpan<char> content,
        int lead,
        ReadOnlySpan<char> trimmed,
        ReadOnlySpan<char> src,
        List<LineInfo> lines,
        int lineIdx,
        int bqDepth)
    {
        if (TryMatchFenceOpen(trimmed, lead, out _, out _, out _))
        {
            return true;
        }

        if (lead <= 3 && (IsThematicBreak(trimmed) || TryMatchAtxHeading(trimmed, out _, out _, out _) || _htmlParser.BlockScanner.TryDetectBlockStart(trimmed, out _)))
        {
            return true;
        }

        if (TryMatchListMarker(content, lead, out _, out _, out _))
        {
            return true;
        }

        if (lead <= 3 && lineIdx + 1 < lines.Count && content.Contains('|') && IsNextLineTableDelimiter(src, lines[lineIdx + 1], bqDepth))
        {
            return true;
        }

        return false;
    }

    private void EnsureBlockSpacing(int blockquoteDepth, int sourceOffset)
    {
        if (_blocks.Count > 0 && _blocks[^1] is not MarkdownBlock.BlankLine)
        {
            int sepDepth = Math.Min(_blocks[^1].BlockquoteDepth, blockquoteDepth);
            _blocks.Add(new MarkdownBlock.BlankLine
            {
                BlockquoteDepth = sepDepth,
                SourceOffset = sourceOffset,
            });
        }
    }

    internal static List<LineInfo> SplitLineBounds(ReadOnlySpan<char> src, bool includeTrailingEmpty = false)
    {
        List<LineInfo> lines = new(Math.Max(16, src.Length / 40));
        int pos = 0;
        while (pos <= src.Length)
        {
            int nl = src[pos..].IndexOf('\n');
            if (nl < 0)
            {
                if (pos < src.Length || includeTrailingEmpty || lines.Count == 0)
                {
                    lines.Add(new LineInfo(pos, src.Length - pos));
                }

                break;
            }

            int end = pos + nl;
            int contentEnd = end > pos && src[end - 1] == '\r' ? end - 1 : end;
            lines.Add(new LineInfo(pos, contentEnd - pos));
            pos = end + 1;
            if (pos == src.Length && !includeTrailingEmpty)
            {
                break;
            }
        }

        return lines;
    }

    private static void StripBlockquotePrefix(ReadOnlySpan<char> src, int lineStart, int lineLen, out int depth, out int contentStart, out int contentLen)
    {
        depth = 0;
        int pos = lineStart;
        int end = lineStart + lineLen;

        while (pos < end)
        {
            int sp = 0;
            while (pos + sp < end && sp < 3 && src[pos + sp] == ' ')
            {
                sp++;
            }

            if (pos + sp < end && src[pos + sp] == '>')
            {
                depth++;
                pos += sp + 1;
                if (pos < end && src[pos] == ' ')
                {
                    pos++;
                }

                continue;
            }

            break;
        }

        contentStart = pos;
        contentLen = end - pos;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int CountLeadingSpaces(ReadOnlySpan<char> span)
    {
        int i = 0;
        while (i < span.Length && span[i] == ' ')
        {
            i++;
        }

        return i;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int TrimEndSpaces(ReadOnlySpan<char> src, int start, int length)
    {
        int len = length;
        while (len > 0 && src[start + len - 1] == ' ')
        {
            len--;
        }

        return len;
    }

    private static bool TryStripHardBreak(ReadOnlySpan<char> line, out int cleanLen)
    {
        if (line.Length >= 2 && line[^1] == ' ' && line[^2] == ' ')
        {
            int len = line.Length;
            while (len > 0 && line[len - 1] == ' ')
            {
                len--;
            }

            cleanLen = len;
            return true;
        }

        if (line.Length >= 1 && line[^1] == '\\')
        {
            cleanLen = line.Length - 1;
            return true;
        }

        cleanLen = line.Length;
        return false;
    }

    private static bool TryMatchFenceOpen(ReadOnlySpan<char> trimmed, int leadingSpaces, out char fenceChar, out int fenceLen, out int infoStartRel)
    {
        fenceChar = '\0';
        fenceLen = 0;
        infoStartRel = 0;
        if (trimmed.Length < 3 || trimmed[0] is not ('`' or '~'))
        {
            return false;
        }

        // Allow fences at top level (<= 3 spaces) or indented inside a list item.
        if (leadingSpaces > 16)
        {
            return false;
        }

        char ch = trimmed[0];
        int count = 0;
        while (count < trimmed.Length && trimmed[count] == ch)
        {
            count++;
        }

        if (count < 3)
        {
            return false;
        }

        if (ch == '`' && trimmed[count..].Contains('`'))
        {
            return false;
        }

        fenceChar = ch;
        fenceLen = count;
        infoStartRel = count;
        return true;
    }

    private static bool IsThematicBreak(ReadOnlySpan<char> trimmed)
    {
        if (trimmed.Length < 3 || trimmed[0] is not ('-' or '*' or '_'))
        {
            return false;
        }

        char marker = trimmed[0];
        int count = 0;
        for (int i = 0; i < trimmed.Length; i++)
        {
            char c = trimmed[i];
            if (c == marker)
            {
                count++;
            }
            else if (c is not (' ' or '\t'))
            {
                return false;
            }
        }

        return count >= 3;
    }

    private static bool TryMatchAtxHeading(ReadOnlySpan<char> trimmed, out byte level, out int textRelStart, out int textRelLen)
    {
        level = 0;
        textRelStart = 0;
        textRelLen = 0;

        if (trimmed.IsEmpty || trimmed[0] != '#')
        {
            return false;
        }

        int hashes = 0;
        while (hashes < trimmed.Length && hashes < 7 && trimmed[hashes] == '#')
        {
            hashes++;
        }

        if (hashes is 0 or > 6)
        {
            return false;
        }

        if (hashes < trimmed.Length && trimmed[hashes] is not (' ' or '\t'))
        {
            return false;
        }

        int start = hashes;
        while (start < trimmed.Length && trimmed[start] is ' ' or '\t')
        {
            start++;
        }

        int end = trimmed.Length;
        while (end > start && trimmed[end - 1] is ' ' or '\t')
        {
            end--;
        }

        // Optional closing ### sequence preceded by whitespace
        int check = end;
        while (check > start && trimmed[check - 1] == '#')
        {
            check--;
        }

        if (check < end && (check == start || trimmed[check - 1] is ' ' or '\t'))
        {
            end = check;
            while (end > start && trimmed[end - 1] is ' ' or '\t')
            {
                end--;
            }
        }

        level = (byte)hashes;
        textRelStart = start;
        textRelLen = end - start;
        return true;
    }

    private static bool TryMatchSetextUnderline(ReadOnlySpan<char> trimmed, out byte level)
    {
        level = 0;
        if (trimmed.IsEmpty || trimmed[0] is not ('=' or '-'))
        {
            return false;
        }

        char ch = trimmed[0];
        int i = 0;
        while (i < trimmed.Length && trimmed[i] == ch)
        {
            i++;
        }

        while (i < trimmed.Length && trimmed[i] is ' ' or '\t')
        {
            i++;
        }

        if (i != trimmed.Length)
        {
            return false;
        }

        level = ch == '=' ? (byte)1 : (byte)2;
        return true;
    }

    private static bool TryMatchListMarker(
        ReadOnlySpan<char> content,
        int leadingSpaces,
        out bool isOrdered,
        out int orderedStart,
        out int contentRel)
    {
        isOrdered = false;
        orderedStart = 1;
        contentRel = 0;

        if (leadingSpaces >= content.Length)
        {
            return false;
        }

        ReadOnlySpan<char> rest = content[leadingSpaces..];
        if (rest.Length >= 2 && rest[0] is '-' or '*' or '+' && rest[1] is ' ' or '\t')
        {
            isOrdered = false;
            contentRel = leadingSpaces + 2;
            while (contentRel < content.Length && content[contentRel] == ' ')
            {
                contentRel++;
            }

            return true;
        }

        int digits = 0;
        int num = 0;
        while (digits < rest.Length && digits < 9 && char.IsAsciiDigit(rest[digits]))
        {
            num = (num * 10) + (rest[digits] - '0');
            digits++;
        }

        if (digits > 0 && digits + 1 < rest.Length && rest[digits] is '.' or ')' && rest[digits + 1] is ' ' or '\t')
        {
            isOrdered = true;
            orderedStart = num;
            contentRel = leadingSpaces + digits + 2;
            while (contentRel < content.Length && content[contentRel] == ' ')
            {
                contentRel++;
            }

            return true;
        }

        return false;
    }

    private static bool IsNextLineTableDelimiter(ReadOnlySpan<char> src, LineInfo nextLine, int expectedBqDepth)
    {
        StripBlockquotePrefix(src, nextLine.Start, nextLine.Length, out int nextBq, out int cs, out int cl);
        return nextBq == expectedBqDepth && GfmTableSyntax.IsDelimiterRow(src.Slice(cs, cl));
    }

    private static readonly string[] CachedSpaces = CreateSpaceTable();

    private static string[] CreateSpaceTable()
    {
        string[] arr = new string[33];
        arr[0] = string.Empty;
        for (int i = 1; i < arr.Length; i++)
        {
            arr[i] = new string(' ', i);
        }

        return arr;
    }

    private static string GetSpaces(int count)
        => (uint)count < (uint)CachedSpaces.Length ? CachedSpaces[count] : new string(' ', count);

    internal readonly record struct LineInfo(int Start, int Length);

    private readonly record struct ListLevel(
        int BlockquoteDepth,
        int MarkerIndent,
        int ContentIndent,
        bool IsOrdered,
        int NextOrdinal,
        int ItemCount);

    internal readonly record struct CodeBlockJob(
        int BlockIndex,
        (int Start, int Length)[] LineSlices,
        string Info,
        int BlockquoteDepth,
        int SourceOffset,
        int SourceLine);
}
