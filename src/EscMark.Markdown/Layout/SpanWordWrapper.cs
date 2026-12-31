using System.Runtime.CompilerServices;
using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Layout;

/// <summary>
/// Word-wraps styled span sequences directly into a <see cref="SpanSlabArena"/> without allocating strings or per-line lists.
/// </summary>
internal sealed class SpanWordWrapper
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int Measure(ReadOnlySpan<StyledSpan> spans)
    {
        int width = 0;
        for (int i = 0; i < spans.Length; i++)
        {
            width += spans[i].Length;
        }

        return width;
    }

    /// <summary>
    /// Wraps <paramref name="spansMemory"/> and emits finalized <see cref="StyledLine"/> entries directly into <paramref name="output"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    internal void WrapIntoLines(
        ReadOnlyMemory<StyledSpan> spansMemory,
        int firstLineWidth,
        int continuationWidth,
        int blockquoteDepth,
        int listMarkerWidth,
        int sourceOffset,
        int? sourceLine,
        byte headingLevel,
        bool bottomRuleOnLastLine,
        LayoutContext context,
        List<StyledLine> output,
        bool centered = false)
    {
        ReadOnlySpan<StyledSpan> spans = spansMemory.Span;
        if (spans.Length == 0)
        {
            ReadOnlyMemory<StyledSpan> emptySpans = context.BuildBlockquoteOnlySpans(blockquoteDepth);
            output.Add(new StyledLine(emptySpans, sourceOffset, headingLevel, sourceLine, hasBottomRule: bottomRuleOnLastLine));
            return;
        }

        int totalLength = Measure(spans);
        if (totalLength <= firstLineWidth)
        {
            int centerPad = centered ? Math.Max(0, (firstLineWidth - totalLength) / 2) : 0;
            ReadOnlyMemory<StyledSpan> lineSpans;
            if (blockquoteDepth == 0 && centerPad == 0)
            {
                lineSpans = spansMemory;
            }
            else
            {
                int mark = context.Arena.Begin();
                if (blockquoteDepth > 0)
                {
                    context.AppendBlockquoteBars(ref mark, blockquoteDepth);
                }

                if (centerPad > 0)
                {
                    context.Arena.Add(new StyledSpan(context.Spaces.Get(centerPad), MarkdownStyles.NonSelectablePadding), ref mark);
                }

                context.Arena.AddRange(spans, ref mark);
                lineSpans = context.Arena.Commit(mark);
            }

            output.Add(new StyledLine(lineSpans, sourceOffset, headingLevel, sourceLine, hasBottomRule: bottomRuleOnLastLine));
            return;
        }

        int firstOutputIdx = output.Count;
        DirectLineSink sink = new(
            firstLineWidth,
            continuationWidth,
            blockquoteDepth,
            listMarkerWidth,
            sourceOffset,
            sourceLine,
            headingLevel,
            centered,
            context,
            output);

        for (int i = 0; i < spans.Length; i++)
        {
            int attachedTrailingPunct = ComputeAttachedLeadingPunctuationLength(spans, i);
            WrapSpanDirect(spans[i], attachedTrailingPunct, ref sink);
        }

        sink.Finish();

        if (bottomRuleOnLastLine && output.Count > firstOutputIdx)
        {
            int lastIdx = output.Count - 1;
            StyledLine last = output[lastIdx];
            output[lastIdx] = new StyledLine(
                last.Spans,
                last.SourceOffset,
                last.HeadingLevel,
                last.SourceLineNumber,
                hasBottomRule: true);
        }
    }

    /// <summary>
    /// Wraps cell spans into a caller-owned slice list backed by <paramref name="arena"/> (used for table cell layout).
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    internal int WrapCell(
        ReadOnlyMemory<StyledSpan> spansMemory,
        int columnWidth,
        SpanSlabArena arena,
        List<ReadOnlyMemory<StyledSpan>> destination)
    {
        int startCount = destination.Count;
        ReadOnlySpan<StyledSpan> spans = spansMemory.Span;
        if (spans.Length == 0)
        {
            destination.Add(ReadOnlyMemory<StyledSpan>.Empty);
            return 1;
        }

        int totalLength = Measure(spans);
        if (totalLength <= columnWidth)
        {
            destination.Add(spansMemory);
            return 1;
        }

        CellLineSink sink = new(columnWidth, arena, destination);
        for (int i = 0; i < spans.Length; i++)
        {
            int attachedTrailingPunct = ComputeAttachedLeadingPunctuationLength(spans, i);
            WrapSpanCell(spans[i], attachedTrailingPunct, ref sink);
        }

        sink.Finish();
        return destination.Count - startCount;
    }

    private static int ComputeAttachedLeadingPunctuationLength(ReadOnlySpan<StyledSpan> spans, int currentIndex)
    {
        if (currentIndex + 1 >= spans.Length)
        {
            return 0;
        }

        ReadOnlySpan<char> nextText = spans[currentIndex + 1].TextSpan;
        int len = 0;
        while (len < nextText.Length && nextText[len] is ',' or '.' or ';' or ':' or ')' or ']' or '!' or '?')
        {
            len++;
        }

        return len;
    }

    private static void WrapSpanDirect(in StyledSpan span, int attachedTrailingPunct, ref DirectLineSink sink)
    {
        ReadOnlySpan<char> fullText = span.TextSpan;
        if (fullText.IsEmpty)
        {
            return;
        }

        bool isAtomic = span.Style.Flags.HasFlag(TextStyleFlags.InlineImage)
            || (span.Style.Background is not null && span.LinkTarget is not null);

        bool leadingSpaceOnContinuation = sink.CurrentWidth == 0 && sink.LineIndex > 0 && fullText[0] == ' ';
        if (sink.CurrentWidth + fullText.Length + attachedTrailingPunct <= sink.Limit && !leadingSpaceOnContinuation)
        {
            sink.AddSpan(in span);
            sink.CurrentWidth += fullText.Length;
            return;
        }

        if (isAtomic && fullText.Length <= Math.Max(sink.Limit, sink.ContinuationWidth))
        {
            if (sink.CurrentWidth > 0 && sink.CurrentWidth + fullText.Length + attachedTrailingPunct > sink.Limit)
            {
                sink.StartNewLine();
            }

            sink.AddSpan(in span);
            sink.CurrentWidth += fullText.Length;
            return;
        }

        int pos = 0;
        int runStart = -1;
        int runEnd = 0;

        while (pos < fullText.Length)
        {
            ReadNextToken(fullText, ref pos, out int tokenStart, out int tokenEnd, out bool isSpaceRun);
            int tokenLength = tokenEnd - tokenStart;
            int extraPunct = pos >= fullText.Length && !isSpaceRun ? attachedTrailingPunct : 0;

            if (isSpaceRun && sink.CurrentWidth == 0 && sink.LineIndex > 0)
            {
                continue;
            }

            if (sink.CurrentWidth + tokenLength + extraPunct <= sink.Limit)
            {
                if (runStart < 0)
                {
                    runStart = tokenStart;
                }

                runEnd = tokenEnd;
                sink.CurrentWidth += tokenLength;
                continue;
            }

            FlushRunDirect(in span, ref runStart, runEnd, ref sink);

            if (isSpaceRun)
            {
                sink.StartNewLine();
                continue;
            }

            if (sink.CurrentWidth > 0 && tokenLength <= sink.ContinuationWidth)
            {
                sink.StartNewLine();
                runStart = tokenStart;
                runEnd = tokenStart + tokenLength;
                sink.CurrentWidth = tokenLength;
                continue;
            }

            int offset = 0;
            while (offset < tokenLength)
            {
                int remaining = sink.Limit - sink.CurrentWidth;
                if (remaining <= 0)
                {
                    sink.StartNewLine();
                    remaining = sink.Limit;
                }

                int take = Math.Min(remaining, tokenLength - offset);
                EmitSliceDirect(in span, tokenStart + offset, take, ref sink);
                sink.CurrentWidth += take;
                offset += take;
            }
        }

        FlushRunDirect(in span, ref runStart, runEnd, ref sink);
    }

    private static void WrapSpanCell(in StyledSpan span, int attachedTrailingPunct, ref CellLineSink sink)
    {
        ReadOnlySpan<char> fullText = span.TextSpan;
        if (fullText.IsEmpty)
        {
            return;
        }

        bool isAtomic = span.Style.Flags.HasFlag(TextStyleFlags.InlineImage)
            || (span.Style.Background is not null && span.LinkTarget is not null);

        bool leadingSpaceOnContinuation = sink.CurrentWidth == 0 && sink.LineIndex > 0 && fullText[0] == ' ';
        if (sink.CurrentWidth + fullText.Length + attachedTrailingPunct <= sink.Limit && !leadingSpaceOnContinuation)
        {
            sink.AddSpan(in span);
            sink.CurrentWidth += fullText.Length;
            return;
        }

        if (isAtomic && fullText.Length <= sink.Limit)
        {
            if (sink.CurrentWidth > 0 && sink.CurrentWidth + fullText.Length + attachedTrailingPunct > sink.Limit)
            {
                sink.StartNewLine();
            }

            sink.AddSpan(in span);
            sink.CurrentWidth += fullText.Length;
            return;
        }

        int pos = 0;
        int runStart = -1;
        int runEnd = 0;

        while (pos < fullText.Length)
        {
            ReadNextToken(fullText, ref pos, out int tokenStart, out int tokenEnd, out bool isSpaceRun);
            int tokenLength = tokenEnd - tokenStart;
            int extraPunct = pos >= fullText.Length && !isSpaceRun ? attachedTrailingPunct : 0;

            if (isSpaceRun && sink.CurrentWidth == 0 && sink.LineIndex > 0)
            {
                continue;
            }

            if (sink.CurrentWidth + tokenLength + extraPunct <= sink.Limit)
            {
                if (runStart < 0)
                {
                    runStart = tokenStart;
                }

                runEnd = tokenEnd;
                sink.CurrentWidth += tokenLength;
                continue;
            }

            FlushRunCell(in span, ref runStart, runEnd, ref sink);

            if (isSpaceRun)
            {
                sink.StartNewLine();
                continue;
            }

            if (sink.CurrentWidth > 0 && tokenLength <= sink.Limit)
            {
                sink.StartNewLine();
                runStart = tokenStart;
                runEnd = tokenStart + tokenLength;
                sink.CurrentWidth = tokenLength;
                continue;
            }

            int offset = 0;
            while (offset < tokenLength)
            {
                int remaining = sink.Limit - sink.CurrentWidth;
                if (remaining <= 0)
                {
                    sink.StartNewLine();
                    remaining = sink.Limit;
                }

                int take = Math.Min(remaining, tokenLength - offset);
                EmitSliceCell(in span, tokenStart + offset, take, ref sink);
                sink.CurrentWidth += take;
                offset += take;
            }
        }

        FlushRunCell(in span, ref runStart, runEnd, ref sink);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void ReadNextToken(
        ReadOnlySpan<char> text,
        ref int pos,
        out int tokenStart,
        out int tokenEnd,
        out bool isSpaceRun)
    {
        tokenStart = pos;
        int nextSpace = text[pos..].IndexOf(' ');
        if (nextSpace == 0)
        {
            tokenEnd = pos + 1;
            while (tokenEnd < text.Length && text[tokenEnd] == ' ')
            {
                tokenEnd++;
            }

            isSpaceRun = true;
        }
        else
        {
            tokenEnd = nextSpace < 0 ? text.Length : pos + nextSpace;
            isSpaceRun = false;
        }

        pos = tokenEnd;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void FlushRunDirect(in StyledSpan span, ref int runStart, int runEnd, ref DirectLineSink sink)
    {
        if (runStart >= 0)
        {
            EmitSliceDirect(in span, runStart, runEnd - runStart, ref sink);
            runStart = -1;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void EmitSliceDirect(in StyledSpan span, int localStart, int localLength, ref DirectLineSink sink)
    {
        if (localLength <= 0)
        {
            return;
        }

        if (localStart == 0 && localLength == span.Length)
        {
            sink.AddSpan(in span);
            return;
        }

        SourceRange? src = SliceSourceRange(in span, localStart, localLength);
        sink.AddSpan(span.Slice(localStart, localLength, src));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void FlushRunCell(in StyledSpan span, ref int runStart, int runEnd, ref CellLineSink sink)
    {
        if (runStart >= 0)
        {
            EmitSliceCell(in span, runStart, runEnd - runStart, ref sink);
            runStart = -1;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void EmitSliceCell(in StyledSpan span, int localStart, int localLength, ref CellLineSink sink)
    {
        if (localLength <= 0)
        {
            return;
        }

        if (localStart == 0 && localLength == span.Length)
        {
            sink.AddSpan(in span);
            return;
        }

        SourceRange? src = SliceSourceRange(in span, localStart, localLength);
        sink.AddSpan(span.Slice(localStart, localLength, src));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static SourceRange? SliceSourceRange(in StyledSpan span, int localOffset, int localLength)
    {
        if (span.Source is not { Length: > 0 } source || localLength <= 0)
        {
            return null;
        }

        if (source.Length == span.Length)
        {
            return new SourceRange(source.Start + localOffset, localLength);
        }

        int textLen = Math.Max(1, span.Length);
        int relStart = (localOffset * source.Length) / textLen;
        int relEnd = ((localOffset + localLength) * source.Length) / textLen;
        return new SourceRange(source.Start + relStart, Math.Max(1, relEnd - relStart));
    }

    private ref struct DirectLineSink
    {
        private readonly LayoutContext _context;
        private readonly List<StyledLine> _output;
        private readonly int _blockquoteDepth;
        private readonly int _listMarkerWidth;
        private readonly int _sourceOffset;
        private readonly int? _sourceLine;
        private readonly byte _headingLevel;
        private readonly bool _centered;
        private int _mark;

        public DirectLineSink(
            int firstLineWidth,
            int continuationWidth,
            int blockquoteDepth,
            int listMarkerWidth,
            int sourceOffset,
            int? sourceLine,
            byte headingLevel,
            bool centered,
            LayoutContext context,
            List<StyledLine> output)
        {
            _context = context;
            _output = output;
            _blockquoteDepth = blockquoteDepth;
            _listMarkerWidth = listMarkerWidth;
            _sourceOffset = sourceOffset;
            _sourceLine = sourceLine;
            _headingLevel = headingLevel;
            _centered = centered;
            ContinuationWidth = continuationWidth;
            Limit = firstLineWidth;
            CurrentWidth = 0;
            LineIndex = 0;
            _mark = context.Arena.Begin();
            BeginLinePrefix(isFirst: true);
        }

        public int ContinuationWidth { get; }

        public int Limit { get; private set; }

        public int CurrentWidth { get; set; }

        public int LineIndex { get; private set; }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void AddSpan(in StyledSpan span) => _context.Arena.Add(in span, ref _mark);

        public void StartNewLine()
        {
            EmitCurrentLine();
            LineIndex++;
            CurrentWidth = 0;
            Limit = ContinuationWidth;
            _mark = _context.Arena.Begin();
            BeginLinePrefix(isFirst: false);
        }

        public void Finish() => EmitCurrentLine();

        private void BeginLinePrefix(bool isFirst)
        {
            if (_blockquoteDepth > 0)
            {
                _context.AppendBlockquoteBars(ref _mark, _blockquoteDepth);
            }

            if (!isFirst && _listMarkerWidth > 0)
            {
                _context.Arena.Add(new StyledSpan(_context.Spaces.Get(_listMarkerWidth), MarkdownStyles.NonSelectablePadding), ref _mark);
            }
        }

        private void EmitCurrentLine()
        {
            ReadOnlyMemory<StyledSpan> committed = _context.Arena.Commit(_mark);
            if (_centered)
            {
                ReadOnlySpan<StyledSpan> existing = committed.Span;
                int skip = _blockquoteDepth;
                int lastIdx = existing.Length - 1;
                int visibleWidth = 0;
                while (lastIdx >= skip
                    && existing[lastIdx].Style.Background is null
                    && existing[lastIdx].Text.AsSpan().Trim().IsEmpty)
                {
                    lastIdx--;
                }

                for (int i = skip; i <= lastIdx; i++)
                {
                    visibleWidth += existing[i].Length;
                }

                int pad = Math.Max(0, (Limit - visibleWidth) / 2);
                if (pad > 0 || lastIdx < existing.Length - 1)
                {
                    int cMark = _context.Arena.Begin();
                    if (_blockquoteDepth > 0)
                    {
                        _context.AppendBlockquoteBars(ref cMark, _blockquoteDepth);
                    }

                    if (pad > 0)
                    {
                        _context.Arena.Add(new StyledSpan(_context.Spaces.Get(pad), MarkdownStyles.NonSelectablePadding), ref cMark);
                    }

                    for (int i = skip; i <= lastIdx; i++)
                    {
                        _context.Arena.Add(existing[i], ref cMark);
                    }

                    committed = _context.Arena.Commit(cMark);
                }
            }

            _output.Add(new StyledLine(
                committed,
                _sourceOffset,
                _headingLevel,
                LineIndex == 0 ? _sourceLine : null));
        }
    }

    private ref struct CellLineSink
    {
        private readonly SpanSlabArena _arena;
        private readonly List<ReadOnlyMemory<StyledSpan>> _destination;
        private int _mark;

        public CellLineSink(int columnWidth, SpanSlabArena arena, List<ReadOnlyMemory<StyledSpan>> destination)
        {
            _arena = arena;
            _destination = destination;
            Limit = columnWidth;
            CurrentWidth = 0;
            LineIndex = 0;
            _mark = arena.Begin();
        }

        public int Limit { get; }

        public int CurrentWidth { get; set; }

        public int LineIndex { get; private set; }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void AddSpan(in StyledSpan span) => _arena.Add(in span, ref _mark);

        public void StartNewLine()
        {
            _destination.Add(_arena.Commit(_mark));
            LineIndex++;
            CurrentWidth = 0;
            _mark = _arena.Begin();
        }

        public void Finish() => _destination.Add(_arena.Commit(_mark));
    }
}
