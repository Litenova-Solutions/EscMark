using System.Runtime.CompilerServices;
using EscMark.Markdown.Abstractions.Parsing;

namespace EscMark.Markdown.Layout;

/// <summary>
/// Word-wraps styled span sequences across first-line and continuation column widths with zero unnecessary allocations.
/// </summary>
internal sealed class SpanWordWrapper
{
    internal static int Measure(IReadOnlyList<StyledSpan> spans)
    {
        int width = 0;
        for (int i = 0; i < spans.Count; i++)
        {
            width += spans[i].Text.Length;
        }

        return width;
    }

    internal List<List<StyledSpan>> Wrap(IReadOnlyList<StyledSpan> spans, int firstLineWidth, int continuationWidth)
    {
        if (spans.Count == 0)
        {
            return [[]];
        }

        int totalLength = Measure(spans);
        if (totalLength <= firstLineWidth)
        {
            return [CloneSpans(spans)];
        }

        WrapState state = new(firstLineWidth, continuationWidth, totalLength);
        for (int i = 0; i < spans.Count; i++)
        {
            WrapSpan(spans[i], state);
        }

        state.Finish();
        return state.Lines;
    }

    private static void WrapSpan(StyledSpan span, WrapState state)
    {
        string fullText = span.Text;
        if (fullText.Length == 0)
        {
            return;
        }

        bool leadingSpaceOnContinuation = state.CurrentWidth == 0 && state.Lines.Count > 0 && fullText[0] == ' ';
        if (state.CurrentWidth + fullText.Length <= state.Limit && !leadingSpaceOnContinuation)
        {
            state.CurrentLine.Add(span);
            state.CurrentWidth += fullText.Length;
            return;
        }

        WrapTokens(span, fullText.AsSpan(), state);
    }

    private static void WrapTokens(StyledSpan span, ReadOnlySpan<char> text, WrapState state)
    {
        int pos = 0;
        int? runStart = null;
        int runEnd = 0;

        while (pos < text.Length)
        {
            ReadNextToken(text, ref pos, out int tokenStart, out int tokenEnd, out bool isSpaceRun);
            int tokenLength = tokenEnd - tokenStart;

            if (isSpaceRun && state.CurrentWidth == 0 && state.Lines.Count > 0)
            {
                continue;
            }

            if (state.CurrentWidth + tokenLength <= state.Limit)
            {
                runStart ??= tokenStart;
                runEnd = tokenEnd;
                state.CurrentWidth += tokenLength;
                continue;
            }

            FlushRun(span, ref runStart, runEnd, state.CurrentLine);
            HandleOverflowToken(span, tokenStart, tokenLength, isSpaceRun, ref runStart, ref runEnd, state);
        }

        FlushRun(span, ref runStart, runEnd, state.CurrentLine);
    }

    private static void HandleOverflowToken(
        StyledSpan span,
        int tokenStart,
        int tokenLength,
        bool isSpaceRun,
        ref int? runStart,
        ref int runEnd,
        WrapState state)
    {
        if (isSpaceRun)
        {
            state.StartNewLine();
            return;
        }

        if (state.CurrentWidth > 0 && tokenLength <= state.ContinuationWidth)
        {
            state.StartNewLine();
            runStart = tokenStart;
            runEnd = tokenStart + tokenLength;
            state.CurrentWidth = tokenLength;
            return;
        }

        SplitLongToken(span, tokenStart, tokenLength, state);
    }

    private static void SplitLongToken(StyledSpan span, int tokenStart, int tokenLength, WrapState state)
    {
        int offset = 0;
        while (offset < tokenLength)
        {
            int remaining = state.Limit - state.CurrentWidth;
            if (remaining <= 0)
            {
                state.StartNewLine();
                remaining = state.Limit;
            }

            int take = Math.Min(remaining, tokenLength - offset);
            EmitSlice(state.CurrentLine, span, tokenStart + offset, take);
            state.CurrentWidth += take;
            offset += take;
        }
    }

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
    private static void FlushRun(StyledSpan span, ref int? runStart, int runEnd, List<StyledSpan> line)
    {
        if (runStart is { } start)
        {
            EmitSlice(line, span, start, runEnd - start);
            runStart = null;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void EmitSlice(List<StyledSpan> line, StyledSpan span, int localStart, int localLength)
    {
        if (localLength <= 0)
        {
            return;
        }

        if (localStart == 0 && localLength == span.Text.Length)
        {
            line.Add(span);
            return;
        }

        SourceRange? src = SliceSourceRange(span, localStart, localLength);
        line.Add(new StyledSpan(span.Text.Substring(localStart, localLength), span.Style, span.LinkTarget, src));
    }

    private static SourceRange? SliceSourceRange(StyledSpan span, int localOffset, int localLength)
    {
        if (span.Source is not { Length: > 0 } source || localLength <= 0)
        {
            return null;
        }

        if (source.Length == span.Text.Length)
        {
            return new SourceRange(source.Start + localOffset, localLength);
        }

        int textLen = Math.Max(1, span.Text.Length);
        int relStart = (localOffset * source.Length) / textLen;
        int relEnd = ((localOffset + localLength) * source.Length) / textLen;
        return new SourceRange(source.Start + relStart, Math.Max(1, relEnd - relStart));
    }

    private static List<StyledSpan> CloneSpans(IReadOnlyList<StyledSpan> spans)
    {
        List<StyledSpan> copy = new(spans.Count);
        for (int i = 0; i < spans.Count; i++)
        {
            copy.Add(spans[i]);
        }

        return copy;
    }

    private sealed class WrapState
    {
        public WrapState(int firstLineWidth, int continuationWidth, int totalLength)
        {
            ContinuationWidth = continuationWidth;
            Limit = firstLineWidth;
            Lines = new List<List<StyledSpan>>(Math.Max(2, (totalLength / Math.Max(1, continuationWidth)) + 1));
            CurrentLine = new List<StyledSpan>(8);
        }

        public int ContinuationWidth { get; }

        public int Limit { get; private set; }

        public int CurrentWidth { get; set; }

        public List<List<StyledSpan>> Lines { get; }

        public List<StyledSpan> CurrentLine { get; private set; }

        public void StartNewLine()
        {
            Lines.Add(CurrentLine);
            CurrentLine = [];
            CurrentWidth = 0;
            Limit = ContinuationWidth;
        }

        public void Finish() => Lines.Add(CurrentLine);
    }
}
