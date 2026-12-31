using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Dialogs;

namespace EscMark.Workbench.Input.Keyboard.Editing;

/// <summary>Handles keyboard input while the workspace-wide text search modal is open.</summary>
internal sealed class WorkspaceSearchModalMode : IInputMode
{
    private readonly Workbench _workbench;

    public WorkspaceSearchModalMode(Workbench workbench)
    {
        ArgumentNullException.ThrowIfNull(workbench);
        _workbench = workbench;
    }

    public void HandleKey(InputEvent.KeyPressed key)
    {
        if (_workbench.Dialogs.Overlay is not ActiveOverlay.WorkspaceSearch search)
        {
            return;
        }

        bool alt = key.Modifiers.HasFlag(KeyModifiers.Alt);

        if (alt && key.Key == KeyCode.C)
        {
            _workbench.UpdateWorkspaceSearch(search.Query, !search.MatchCase, search.UseRegex);
            return;
        }

        if (alt && key.Key == KeyCode.R)
        {
            _workbench.UpdateWorkspaceSearch(search.Query, search.MatchCase, !search.UseRegex);
            return;
        }

        switch (key.Key)
        {
            case KeyCode.Escape:
                _workbench.Dialogs.Close();
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.Up:
                _workbench.Dialogs.UpdateOverlay(new ActiveOverlay.WorkspaceSearch
                {
                    Query = search.Query,
                    MatchCase = search.MatchCase,
                    UseRegex = search.UseRegex,
                    HasInvalidRegex = search.HasInvalidRegex,
                    Matches = search.Matches,
                    SelectedIndex = Math.Max(0, search.SelectedIndex - 1),
                });
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.Down:
                _workbench.Dialogs.UpdateOverlay(new ActiveOverlay.WorkspaceSearch
                {
                    Query = search.Query,
                    MatchCase = search.MatchCase,
                    UseRegex = search.UseRegex,
                    HasInvalidRegex = search.HasInvalidRegex,
                    Matches = search.Matches,
                    SelectedIndex = Math.Min(Math.Max(0, search.Matches.Count - 1), search.SelectedIndex + 1),
                });
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.Backspace when search.Query.Length > 0:
                _workbench.UpdateWorkspaceSearch(search.Query[..^1], search.MatchCase, search.UseRegex);
                return;

            case KeyCode.Enter:
                if (search.Matches.Count > 0 && search.SelectedIndex >= 0 && search.SelectedIndex < search.Matches.Count)
                {
                    _workbench.ActivateWorkspaceSearchResult(search.Matches[search.SelectedIndex]);
                }
                else
                {
                    _workbench.Dialogs.Close();
                    _workbench.IsRepaintRequired = true;
                }

                return;
        }
    }

    public bool HandleText(string text)
    {
        if (_workbench.Dialogs.Overlay is not ActiveOverlay.WorkspaceSearch search)
        {
            return false;
        }

        _workbench.UpdateWorkspaceSearch(search.Query + text, search.MatchCase, search.UseRegex);
        return true;
    }
}
