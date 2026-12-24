using EscMark.Markdown.Abstractions.Layout;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Finding;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Components.Chrome;
using EscMark.Workbench.Layout;

namespace EscMark.Workbench.Components.Finding;

/// <summary>
/// Domain aggregate root for the floating Find Bar, owning open/focus state, search index, and layout computation.
/// </summary>
internal sealed class FindBar : IFindBarView
{
    private readonly SearchIndex _index;
    private readonly WorkspaceLayout _layout;
    private readonly WorkbenchChrome _chrome;

    /// <summary>Initializes the Find Bar aggregate.</summary>
    public FindBar(SearchIndex index, WorkspaceLayout layout, WorkbenchChrome chrome)
    {
        ArgumentNullException.ThrowIfNull(index);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(chrome);
        _index = index;
        _layout = layout;
        _chrome = chrome;
    }

    /// <summary>Underlying search index.</summary>
    public SearchIndex Index => _index;

    /// <inheritdoc />
    public bool IsOpen { get; private set; }

    /// <inheritdoc />
    public bool IsInputFocused { get; private set; }

    /// <inheritdoc />
    public bool IsActive => _index.IsActive;

    /// <inheritdoc />
    public string Query => _index.Query;

    /// <inheritdoc />
    public bool MatchCase => _index.MatchCase;

    /// <inheritdoc />
    public SearchResultSet PreviewMatches => _index.GetResults(SearchTarget.Preview);

    /// <inheritdoc />
    public SearchResultSet EditorMatches => _index.GetResults(SearchTarget.Editor);

    /// <inheritdoc />
    public FindBarLayout Layout => ComputeLayout(_layout, _chrome.Focus, _layout.DocumentHeaderHeightPx);

    /// <summary>Opens the floating Find Bar and optionally focuses the query input box.</summary>
    public void Open(bool focusInput = true)
    {
        IsOpen = true;
        IsInputFocused = focusInput;
    }

    /// <summary>Closes the floating Find Bar and clears search results.</summary>
    public void Close()
    {
        IsOpen = false;
        IsInputFocused = false;
        _index.Clear();
    }

    /// <summary>Sets whether keyboard text input is focused on the query box.</summary>
    public void SetInputFocused(bool focused) => IsInputFocused = focused;

    /// <summary>Updates the search query and recomputes matches.</summary>
    public void UpdateQuery(string query, DocumentLayout layout, IReadOnlyTextBuffer? editorBuffer)
    {
        ArgumentNullException.ThrowIfNull(layout);
        _index.Update(query, layout, editorBuffer);
    }

    /// <summary>Toggles case-sensitive matching and recomputes matches.</summary>
    public void ToggleMatchCase(DocumentLayout layout, IReadOnlyTextBuffer? editorBuffer)
    {
        ArgumentNullException.ThrowIfNull(layout);
        _index.ToggleMatchCase(layout, editorBuffer);
    }

    /// <summary>Recomputes search matches against the active document layout and editor buffer.</summary>
    public void Recompute(DocumentLayout layout, IReadOnlyTextBuffer? editorBuffer)
    {
        ArgumentNullException.ThrowIfNull(layout);
        _index.Recompute(layout, editorBuffer);
    }

    /// <summary>Advances to the next match across editor and preview results.</summary>
    public SearchMatch? MoveNext() => _index.MoveNext();

    /// <summary>Moves to the previous match across editor and preview results.</summary>
    public SearchMatch? MovePrevious() => _index.MovePrevious();

    /// <summary>Computes the physical-pixel geometry of the floating Find Bar.</summary>
    public FindBarLayout ComputeLayout(WorkspaceLayout geometry, PaneFocus focus, int documentHeaderHeightPx)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        if (!IsOpen)
        {
            return FindBarLayout.Hidden;
        }

        PaneRect hostPane = ResolveHostPane(geometry, focus);
        if (!hostPane.IsVisible)
        {
            return FindBarLayout.Hidden;
        }

        int cellW = geometry.CellWidthPx;
        int cellH = geometry.CellHeightPx;
        int barH = Math.Max(36, cellH + 16);
        int btnSize = Math.Max(24, barH - 12);
        int caseW = Math.Max(30, (2 * cellW) + 12);
        int countW = Math.Max(68, 9 * cellW);
        int inputW = Math.Clamp(22 * cellW, 150, Math.Max(150, hostPane.Width - caseW - (btnSize * 3) - countW - 72));
        int boxW = 10 + inputW + 8 + countW + 6 + caseW + 6 + btnSize + 4 + btnSize + 6 + btnSize + 10;

        int maxRight = hostPane.Right - geometry.ScrollbarTrackWidthPx - geometry.ScrollbarRightInsetPx - 10;
        int boxX = Math.Max(hostPane.X + 8, maxRight - boxW);
        int boxY = hostPane.Y + documentHeaderHeightPx + 8;

        int innerY = boxY + 6;
        int x = boxX + 10;
        PaneRect inputRect = new(x, innerY, inputW, btnSize);
        x += inputW + 8;
        PaneRect countRect = new(x, innerY, countW, btnSize);
        x += countW + 6;
        PaneRect caseBtn = new(x, innerY, caseW, btnSize);
        x += caseW + 6;
        PaneRect prevBtn = new(x, innerY, btnSize, btnSize);
        x += btnSize + 4;
        PaneRect nextBtn = new(x, innerY, btnSize, btnSize);
        x += btnSize + 6;
        PaneRect closeBtn = new(x, innerY, btnSize, btnSize);

        return new FindBarLayout
        {
            BoxRect = new PaneRect(boxX, boxY, boxW, barH),
            InputRect = inputRect,
            CountRect = countRect,
            CaseButton = caseBtn,
            PrevButton = prevBtn,
            NextButton = nextBtn,
            CloseButton = closeBtn,
        };
    }

    private static PaneRect ResolveHostPane(WorkspaceLayout geometry, PaneFocus focus)
    {
        if (focus == PaneFocus.Editor && geometry.EditorRect.IsVisible)
        {
            return geometry.EditorRect;
        }

        return geometry.PreviewRect.IsVisible ? geometry.PreviewRect : geometry.EditorRect;
    }
}
