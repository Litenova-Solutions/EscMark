using EscMark.Markdown.Abstractions.Layout;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Finding;

namespace EscMark.Workbench.Components.Finding;

/// <summary>
/// Tracks in-document search query, case-sensitivity, and match navigation via one <see cref="SearchResultSet"/> per <see cref="SearchTarget"/>.
/// </summary>
internal sealed class SearchIndex
{
    private readonly TargetSearchState _preview = new(SearchTarget.Preview);
    private readonly TargetSearchState _editor = new(SearchTarget.Editor);

    /// <inheritdoc />
    public string Query { get; private set; } = string.Empty;

    /// <inheritdoc />
    public bool MatchCase { get; private set; }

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

    /// <inheritdoc />
    public void Recompute(DocumentLayout document, IReadOnlyTextBuffer? editorBuffer = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (string.IsNullOrEmpty(Query))
        {
            _preview.Clear();
            _editor.Clear();
            return;
        }

        StringComparison comparison = MatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        ReadOnlySpan<char> needle = Query.AsSpan();
        _preview.RebuildFromPreview(document, needle, comparison);
        _editor.RebuildFromEditor(editorBuffer, needle, comparison);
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
        _preview.Clear();
        _editor.Clear();
    }

    private sealed class TargetSearchState
    {
        private readonly SearchTarget _target;
        private readonly List<SearchMatch> _matches = [];
        private int _activeIndex = -1;

        public TargetSearchState(SearchTarget target)
        {
            _target = target;
            Snapshot = SearchResultSet.Empty(target);
        }

        public SearchResultSet Snapshot { get; private set; }

        public void Clear()
        {
            _matches.Clear();
            _activeIndex = -1;
            Snapshot = SearchResultSet.Empty(_target);
        }

        public void RebuildFromPreview(DocumentLayout document, ReadOnlySpan<char> needle, StringComparison comparison)
        {
            _matches.Clear();
            for (int lineIdx = 0; lineIdx < document.Lines.Count; lineIdx++)
            {
                StyledLine line = document.Lines[lineIdx];
                if (line.IsCodeFrameLine || line.Spans.Count == 0)
                {
                    continue;
                }

                CollectMatches(lineIdx, line.ExtractPlainText().AsSpan(), needle, comparison);
            }

            CommitSnapshot();
        }

        public void RebuildFromEditor(IReadOnlyTextBuffer? buffer, ReadOnlySpan<char> needle, StringComparison comparison)
        {
            _matches.Clear();
            if (buffer is not null)
            {
                IReadOnlyList<string> lines = buffer.Lines;
                for (int lineIdx = 0; lineIdx < lines.Count; lineIdx++)
                {
                    CollectMatches(lineIdx, lines[lineIdx].AsSpan(), needle, comparison);
                }
            }

            CommitSnapshot();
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

        private void CollectMatches(int lineIdx, ReadOnlySpan<char> haystack, ReadOnlySpan<char> needle, StringComparison comparison)
        {
            int offset = 0;
            while (offset < haystack.Length)
            {
                int found = haystack[offset..].IndexOf(needle, comparison);
                if (found < 0)
                {
                    break;
                }

                _matches.Add(new SearchMatch(lineIdx, offset + found, needle.Length));
                offset += found + Math.Max(1, needle.Length);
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
