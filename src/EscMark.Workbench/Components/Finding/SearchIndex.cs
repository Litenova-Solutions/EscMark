using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Finding;

namespace EscMark.Workbench.Components.Finding;

/// <summary>
/// Tracks in-document search query, case-sensitivity, and match navigation via one <see cref="SearchResultSet"/> per <see cref="SearchTarget"/>.
/// Uses SIMD first-character prefiltering, zero-allocation span scanning, and parallel chunk search on large documents.
/// </summary>
internal sealed class SearchIndex
{
    private const int ParallelLineThreshold = 2048;
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(200);

    private readonly TargetSearchState _preview = new(SearchTarget.Preview);
    private readonly TargetSearchState _editor = new(SearchTarget.Editor);

    /// <inheritdoc />
    public string Query { get; private set; } = string.Empty;

    /// <inheritdoc />
    public bool MatchCase { get; private set; }

    /// <summary>Whether the query is interpreted as a regular expression.</summary>
    public bool UseRegex { get; private set; }

    /// <summary>Whether the current regular expression query failed to compile.</summary>
    public bool HasInvalidRegex { get; private set; }

    /// <inheritdoc />
    public bool IsActive => Query.Length > 0;

    /// <inheritdoc />
    public SearchResultSet GetResults(SearchTarget target)
        => target == SearchTarget.Editor ? _editor.Snapshot : _preview.Snapshot;

    /// <inheritdoc />
    public void Update(string query, DocumentLayout document, IReadOnlyTextBuffer? editorBuffer = null)
    {
        Query = query ?? string.Empty;
        Recompute(document, editorBuffer);
    }

    /// <inheritdoc />
    public void ToggleMatchCase(DocumentLayout document, IReadOnlyTextBuffer? editorBuffer = null)
    {
        MatchCase = !MatchCase;
        Recompute(document, editorBuffer);
    }

    /// <summary>Toggles regular expression matching and recomputes matches.</summary>
    public void ToggleUseRegex(DocumentLayout document, IReadOnlyTextBuffer? editorBuffer = null)
    {
        UseRegex = !UseRegex;
        Recompute(document, editorBuffer);
    }

    /// <inheritdoc />
    public void Recompute(DocumentLayout document, IReadOnlyTextBuffer? editorBuffer = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        HasInvalidRegex = false;
        if (string.IsNullOrEmpty(Query))
        {
            _preview.Clear();
            _editor.Clear();
            return;
        }

        if (UseRegex)
        {
            Regex regex;
            try
            {
                RegexOptions options = RegexOptions.Compiled | (MatchCase ? RegexOptions.None : RegexOptions.IgnoreCase);
                regex = new Regex(Query, options, RegexTimeout);
            }
            catch (ArgumentException)
            {
                HasInvalidRegex = true;
                _preview.Clear();
                _editor.Clear();
                return;
            }

            _preview.RebuildFromPreviewRegex(document, regex);
            _editor.RebuildFromEditorRegex(editorBuffer, regex);
            return;
        }

        StringComparison comparison = MatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        NeedleMatcher matcher = new(Query, MatchCase);
        _preview.RebuildFromPreview(document, in matcher, comparison);
        _editor.RebuildFromEditor(editorBuffer, in matcher, comparison);
    }

    /// <inheritdoc />
    public SearchMatch? MoveNext()
    {
        SearchMatch? editorMatch = _editor.Step(1);
        SearchMatch? previewMatch = _preview.Step(1);
        return previewMatch ?? editorMatch;
    }

    /// <inheritdoc />
    public SearchMatch? MovePrevious()
    {
        SearchMatch? editorMatch = _editor.Step(-1);
        SearchMatch? previewMatch = _preview.Step(-1);
        return previewMatch ?? editorMatch;
    }

    /// <inheritdoc />
    public void Clear()
    {
        Query = string.Empty;
        HasInvalidRegex = false;
        _preview.Clear();
        _editor.Clear();
    }

    private readonly struct NeedleMatcher
    {
        public readonly string Needle;
        public readonly char FirstLower;
        public readonly char FirstUpper;
        public readonly bool MatchCase;
        public readonly bool UseFirstCharPrefilter;

        public NeedleMatcher(string needle, bool matchCase)
        {
            Needle = needle;
            MatchCase = matchCase;
            char first = needle[0];
            if (matchCase)
            {
                FirstLower = first;
                FirstUpper = first;
                UseFirstCharPrefilter = true;
            }
            else if (char.IsAscii(first))
            {
                FirstLower = char.ToLowerInvariant(first);
                FirstUpper = char.ToUpperInvariant(first);
                UseFirstCharPrefilter = true;
            }
            else
            {
                FirstLower = first;
                FirstUpper = first;
                UseFirstCharPrefilter = false;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int FindNext(ReadOnlySpan<char> haystack, int startOffset, StringComparison comparison)
        {
            ReadOnlySpan<char> needle = Needle.AsSpan();
            int len = needle.Length;
            int limit = haystack.Length - len;
            if (startOffset > limit)
            {
                return -1;
            }

            if (!UseFirstCharPrefilter)
            {
                int idx = haystack[startOffset..].IndexOf(needle, comparison);
                return idx < 0 ? -1 : startOffset + idx;
            }

            if (MatchCase)
            {
                int idx = haystack[startOffset..].IndexOf(needle, StringComparison.Ordinal);
                return idx < 0 ? -1 : startOffset + idx;
            }

            int pos = startOffset;
            while (pos <= limit)
            {
                int rel = FirstLower == FirstUpper
                    ? haystack[pos..(limit + 1)].IndexOf(FirstLower)
                    : haystack[pos..(limit + 1)].IndexOfAny(FirstLower, FirstUpper);
                if (rel < 0)
                {
                    return -1;
                }

                pos += rel;
                if (len == 1 || haystack.Slice(pos, len).Equals(needle, StringComparison.OrdinalIgnoreCase))
                {
                    return pos;
                }

                pos++;
            }

            return -1;
        }
    }

    private sealed class TargetSearchState
    {
        private readonly SearchTarget _target;
        private readonly List<SearchMatch> _matches = [];
        private char[] _scratch = new char[512];
        private int _activeIndex = -1;

        public TargetSearchState(SearchTarget target)
        {
            _target = target;
            Snapshot = SearchResultSet.Empty(_target);
        }

        public SearchResultSet Snapshot { get; private set; }

        public void Clear()
        {
            _matches.Clear();
            _activeIndex = -1;
            Snapshot = SearchResultSet.Empty(_target);
        }

        public void RebuildFromPreviewRegex(DocumentLayout document, Regex regex)
        {
            _matches.Clear();
            ReadOnlyMemory<StyledLine> lineMem = document.LineMemory;
            int count = lineMem.Length > 0 ? lineMem.Length : document.Lines.Count;
            ReadOnlySpan<StyledLine> lines = lineMem.Span;
            bool useSpan = lines.Length == count;

            for (int lineIdx = 0; lineIdx < count; lineIdx++)
            {
                StyledLine line = useSpan ? lines[lineIdx] : document.Lines[lineIdx];
                if (line.IsCodeFrameLine || line.Spans.IsEmpty)
                {
                    continue;
                }

                string text = ExtractPlainText(in line, ref _scratch);
                CollectRegexMatches(lineIdx, text, regex, _matches);
            }

            CommitSnapshot();
        }

        public void RebuildFromEditorRegex(IReadOnlyTextBuffer? buffer, Regex regex)
        {
            _matches.Clear();
            if (buffer is not null)
            {
                IReadOnlyList<string> lines = buffer.Lines;
                for (int lineIdx = 0; lineIdx < lines.Count; lineIdx++)
                {
                    CollectRegexMatches(lineIdx, lines[lineIdx], regex, _matches);
                }
            }

            CommitSnapshot();
        }

        private static string ExtractPlainText(in StyledLine line, ref char[] scratch)
        {
            ReadOnlySpan<StyledSpan> spans = line.Spans.Span;
            if (spans.Length == 1)
            {
                return spans[0].TextSpan.ToString();
            }

            int totalLen = 0;
            for (int i = 0; i < spans.Length; i++)
            {
                totalLen += spans[i].Length;
            }

            if (scratch.Length < totalLen)
            {
                scratch = new char[Math.Max(totalLen, scratch.Length * 2)];
            }

            int written = line.CopyPlainTextTo(scratch.AsSpan(0, totalLen));
            return new string(scratch, 0, written);
        }

        private static void CollectRegexMatches(int lineIdx, string text, Regex regex, List<SearchMatch> destination)
        {
            try
            {
                MatchCollection found = regex.Matches(text);
                for (int i = 0; i < found.Count; i++)
                {
                    Match m = found[i];
                    if (m.Length > 0)
                    {
                        destination.Add(new SearchMatch(lineIdx, m.Index, m.Length));
                    }
                }
            }
            catch (RegexMatchTimeoutException)
            {
                // Skip pathological lines without stalling the UI thread.
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        public void RebuildFromPreview(DocumentLayout document, in NeedleMatcher matcher, StringComparison comparison)
        {
            _matches.Clear();
            ReadOnlyMemory<StyledLine> lineMem = document.LineMemory;
            int count = lineMem.Length > 0 ? lineMem.Length : document.Lines.Count;

            if (count >= ParallelLineThreshold && lineMem.Length == count && Environment.ProcessorCount > 1)
            {
                RebuildPreviewParallel(lineMem, matcher, comparison);
                CommitSnapshot();
                return;
            }

            ReadOnlySpan<StyledLine> lines = lineMem.Span;
            bool useSpan = lines.Length == count;

            for (int lineIdx = 0; lineIdx < count; lineIdx++)
            {
                StyledLine line = useSpan ? lines[lineIdx] : document.Lines[lineIdx];
                if (line.IsCodeFrameLine || line.Spans.IsEmpty)
                {
                    continue;
                }

                SearchPreviewLine(lineIdx, in line, in matcher, comparison, ref _scratch, _matches);
            }

            CommitSnapshot();
        }

        private void RebuildPreviewParallel(ReadOnlyMemory<StyledLine> lineMem, NeedleMatcher matcher, StringComparison comparison)
        {
            int count = lineMem.Length;
            int workers = Math.Clamp(Environment.ProcessorCount / 2, 2, 8);
            int chunkSize = (count + workers - 1) / workers;
            int chunkCount = (count + chunkSize - 1) / chunkSize;
            List<SearchMatch>?[] chunkMatches = new List<SearchMatch>?[chunkCount];

            Parallel.For(0, chunkCount, chunkIdx =>
            {
                int start = chunkIdx * chunkSize;
                int end = Math.Min(count, start + chunkSize);
                ReadOnlySpan<StyledLine> slice = lineMem.Span;
                char[] scratch = new char[512];
                List<SearchMatch>? local = null;

                for (int lineIdx = start; lineIdx < end; lineIdx++)
                {
                    StyledLine line = slice[lineIdx];
                    if (line.IsCodeFrameLine || line.Spans.IsEmpty)
                    {
                        continue;
                    }

                    SearchPreviewLineLazy(lineIdx, in line, in matcher, comparison, ref scratch, ref local);
                }

                chunkMatches[chunkIdx] = local;
            });

            for (int c = 0; c < chunkCount; c++)
            {
                if (chunkMatches[c] is { Count: > 0 } local)
                {
                    _matches.AddRange(local);
                }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        public void RebuildFromEditor(IReadOnlyTextBuffer? buffer, in NeedleMatcher matcher, StringComparison comparison)
        {
            _matches.Clear();
            if (buffer is not null)
            {
                IReadOnlyList<string> lines = buffer.Lines;
                int count = lines.Count;
                if (count >= ParallelLineThreshold && Environment.ProcessorCount > 1)
                {
                    RebuildEditorParallel(lines, matcher, comparison);
                }
                else
                {
                    int minLen = matcher.Needle.Length;
                    for (int lineIdx = 0; lineIdx < count; lineIdx++)
                    {
                        string text = lines[lineIdx];
                        if (text.Length >= minLen)
                        {
                            CollectMatches(lineIdx, text.AsSpan(), in matcher, comparison, _matches);
                        }
                    }
                }
            }

            CommitSnapshot();
        }

        private void RebuildEditorParallel(IReadOnlyList<string> lines, NeedleMatcher matcher, StringComparison comparison)
        {
            int count = lines.Count;
            int workers = Math.Clamp(Environment.ProcessorCount / 2, 2, 8);
            int chunkSize = (count + workers - 1) / workers;
            int chunkCount = (count + chunkSize - 1) / chunkSize;
            List<SearchMatch>?[] chunkMatches = new List<SearchMatch>?[chunkCount];
            int minLen = matcher.Needle.Length;

            Parallel.For(0, chunkCount, chunkIdx =>
            {
                int start = chunkIdx * chunkSize;
                int end = Math.Min(count, start + chunkSize);
                List<SearchMatch>? local = null;

                for (int lineIdx = start; lineIdx < end; lineIdx++)
                {
                    string text = lines[lineIdx];
                    if (text.Length >= minLen)
                    {
                        CollectMatchesLazy(lineIdx, text.AsSpan(), in matcher, comparison, ref local);
                    }
                }

                chunkMatches[chunkIdx] = local;
            });

            for (int c = 0; c < chunkCount; c++)
            {
                if (chunkMatches[c] is { Count: > 0 } local)
                {
                    _matches.AddRange(local);
                }
            }
        }

        public SearchMatch? Step(int delta)
        {
            if (_matches.Count == 0)
            {
                return null;
            }

            _activeIndex = (_activeIndex + delta + _matches.Count) % _matches.Count;
            CommitSnapshot();
            return _matches[_activeIndex];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void SearchPreviewLine(
            int lineIdx,
            in StyledLine line,
            in NeedleMatcher matcher,
            StringComparison comparison,
            ref char[] scratch,
            List<SearchMatch> destination)
        {
            ReadOnlySpan<StyledSpan> spans = line.Spans.Span;
            int minLen = matcher.Needle.Length;
            if (spans.Length == 1)
            {
                ReadOnlySpan<char> single = spans[0].TextSpan;
                if (single.Length >= minLen)
                {
                    CollectMatches(lineIdx, single, in matcher, comparison, destination);
                }

                return;
            }

            int totalLen = 0;
            for (int i = 0; i < spans.Length; i++)
            {
                totalLen += spans[i].Length;
            }

            if (totalLen < minLen)
            {
                return;
            }

            if (scratch.Length < totalLen)
            {
                scratch = new char[Math.Max(totalLen, scratch.Length * 2)];
            }

            int written = line.CopyPlainTextTo(scratch.AsSpan(0, totalLen));
            CollectMatches(lineIdx, scratch.AsSpan(0, written), in matcher, comparison, destination);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void SearchPreviewLineLazy(
            int lineIdx,
            in StyledLine line,
            in NeedleMatcher matcher,
            StringComparison comparison,
            ref char[] scratch,
            ref List<SearchMatch>? destination)
        {
            ReadOnlySpan<StyledSpan> spans = line.Spans.Span;
            int minLen = matcher.Needle.Length;
            if (spans.Length == 1)
            {
                ReadOnlySpan<char> single = spans[0].TextSpan;
                if (single.Length >= minLen)
                {
                    CollectMatchesLazy(lineIdx, single, in matcher, comparison, ref destination);
                }

                return;
            }

            int totalLen = 0;
            for (int i = 0; i < spans.Length; i++)
            {
                totalLen += spans[i].Length;
            }

            if (totalLen < minLen)
            {
                return;
            }

            if (scratch.Length < totalLen)
            {
                scratch = new char[Math.Max(totalLen, scratch.Length * 2)];
            }

            int written = line.CopyPlainTextTo(scratch.AsSpan(0, totalLen));
            CollectMatchesLazy(lineIdx, scratch.AsSpan(0, written), in matcher, comparison, ref destination);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void CollectMatches(
            int lineIdx,
            ReadOnlySpan<char> haystack,
            in NeedleMatcher matcher,
            StringComparison comparison,
            List<SearchMatch> destination)
        {
            int len = matcher.Needle.Length;
            int step = Math.Max(1, len);
            int pos = matcher.FindNext(haystack, 0, comparison);
            while (pos >= 0)
            {
                destination.Add(new SearchMatch(lineIdx, pos, len));
                pos = matcher.FindNext(haystack, pos + step, comparison);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void CollectMatchesLazy(
            int lineIdx,
            ReadOnlySpan<char> haystack,
            in NeedleMatcher matcher,
            StringComparison comparison,
            ref List<SearchMatch>? destination)
        {
            int pos = matcher.FindNext(haystack, 0, comparison);
            if (pos < 0)
            {
                return;
            }

            destination ??= [];
            int len = matcher.Needle.Length;
            int step = Math.Max(1, len);
            while (pos >= 0)
            {
                destination.Add(new SearchMatch(lineIdx, pos, len));
                pos = matcher.FindNext(haystack, pos + step, comparison);
            }
        }

        private void CommitSnapshot()
        {
            _activeIndex = _matches.Count == 0 ? -1 : Math.Clamp(_activeIndex < 0 ? 0 : _activeIndex, 0, _matches.Count - 1);
            Snapshot = _matches.Count == 0
                ? SearchResultSet.Empty(_target)
                : new SearchResultSet
                {
                    Target = _target,
                    Matches = _matches.ToArray(),
                    ActiveIndex = _activeIndex,
                };
        }
    }
}
