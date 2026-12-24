using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Dialogs;

namespace EscMark.Workbench.Input.Keyboard;

/// <summary>
/// Unified keyboard mode for filterable modal lists (File Finder and Link Picker) to eliminate duplicated selection logic.
/// </summary>
internal sealed class FilterListModalMode : IInputMode
{
    private readonly Workbench _workbench;

    public FilterListModalMode(Workbench workbench)
    {
        ArgumentNullException.ThrowIfNull(workbench);
        _workbench = workbench;
    }

    public void HandleKey(InputEvent.KeyPressed key)
    {
        if (key.Key == KeyCode.Escape)
        {
            _workbench.Dialogs.Close();
            _workbench.IsRepaintRequired = true;
            return;
        }

        switch (_workbench.Dialogs.Overlay)
        {
            case ActiveOverlay.FileFinder finder:
                HandleListKey(
                    key,
                    finder.Query,
                    finder.Matches,
                    finder.SelectedIndex,
                    (q, m, idx) => new ActiveOverlay.FileFinder { Query = q, Matches = m, SelectedIndex = idx },
                    q => _workbench.Workspace.FindFuzzy(q),
                    chosen => _workbench.RequestOpenFile(chosen, revealInTree: true));
                return;

            case ActiveOverlay.LinkPicker picker:
                HandleListKey(
                    key,
                    picker.Query,
                    picker.Matches,
                    picker.SelectedIndex,
                    (q, m, idx) => new ActiveOverlay.LinkPicker { Query = q, Matches = m, SelectedIndex = idx },
                    _workbench.FilterLinks,
                    chosen => _workbench.ActivateLink(chosen.Url));
                return;
        }
    }

    public bool HandleText(string text)
    {
        switch (_workbench.Dialogs.Overlay)
        {
            case ActiveOverlay.FileFinder finder:
            {
                string nextQuery = finder.Query + text;
                _workbench.Dialogs.UpdateOverlay(new ActiveOverlay.FileFinder
                {
                    Query = nextQuery,
                    Matches = _workbench.Workspace.FindFuzzy(nextQuery),
                    SelectedIndex = 0,
                });
                _workbench.IsRepaintRequired = true;
                return true;
            }

            case ActiveOverlay.LinkPicker picker:
            {
                string nextQuery = picker.Query + text;
                _workbench.Dialogs.UpdateOverlay(new ActiveOverlay.LinkPicker
                {
                    Query = nextQuery,
                    Matches = _workbench.FilterLinks(nextQuery),
                    SelectedIndex = 0,
                });
                _workbench.IsRepaintRequired = true;
                return true;
            }

            default:
                return false;
        }
    }

    private void HandleListKey<TItem>(
        InputEvent.KeyPressed key,
        string query,
        IReadOnlyList<TItem> matches,
        int selectedIndex,
        Func<string, IReadOnlyList<TItem>, int, ActiveOverlay> createOverlay,
        Func<string, IReadOnlyList<TItem>> filter,
        Action<TItem> onAccept)
    {
        switch (key.Key)
        {
            case KeyCode.Up:
                _workbench.Dialogs.UpdateOverlay(createOverlay(query, matches, Math.Max(0, selectedIndex - 1)));
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.Down:
                _workbench.Dialogs.UpdateOverlay(createOverlay(query, matches, Math.Min(Math.Max(0, matches.Count - 1), selectedIndex + 1)));
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.Backspace when query.Length > 0:
                string next = query[..^1];
                _workbench.Dialogs.UpdateOverlay(createOverlay(next, filter(next), 0));
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.Enter:
                _workbench.Dialogs.Close();
                if (matches.Count > 0 && selectedIndex >= 0 && selectedIndex < matches.Count)
                {
                    onAccept(matches[selectedIndex]);
                }

                _workbench.IsRepaintRequired = true;
                return;
        }
    }
}
