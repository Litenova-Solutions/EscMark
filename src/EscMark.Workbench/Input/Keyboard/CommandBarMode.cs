using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Input.Keyboard;

/// <summary>Handles Ex command bar input (<c>:</c>) and file-tree inline search prompt (<c>/</c>).</summary>
internal sealed class CommandBarMode : IInputMode
{
    private readonly Workbench _workbench;

    public CommandBarMode(Workbench workbench)
    {
        ArgumentNullException.ThrowIfNull(workbench);
        _workbench = workbench;
    }

    public void HandleKey(InputEvent.KeyPressed key)
    {
        if (_workbench.Chrome.Mode == SessionMode.Search)
        {
            HandleSearchPromptKey(key);
            return;
        }

        switch (key.Key)
        {
            case KeyCode.Escape:
                _workbench.Chrome.SetCommandText(string.Empty);
                _workbench.SetMode(_workbench.IsEditing ? SessionMode.EditNormal : SessionMode.Browse);
                return;

            case KeyCode.Backspace:
                if (_workbench.Chrome.CommandText.Length > 0)
                {
                    _workbench.Chrome.SetCommandText(_workbench.Chrome.CommandText[..^1]);
                    _workbench.IsRepaintRequired = true;
                }
                else
                {
                    _workbench.SetMode(_workbench.IsEditing ? SessionMode.EditNormal : SessionMode.Browse);
                }

                return;

            case KeyCode.Enter:
                string toRun = _workbench.Chrome.CommandText;
                _workbench.Chrome.SetCommandText(string.Empty);
                _workbench.SetMode(_workbench.IsEditing ? SessionMode.EditNormal : SessionMode.Browse);
                _workbench.ExecuteExCommand(toRun);
                _workbench.IsRepaintRequired = true;
                return;
        }
    }

    public bool HandleText(string text)
    {
        if (_workbench.Chrome.Mode == SessionMode.Search)
        {
            string next = _workbench.Chrome.SearchPromptText + text;
            _workbench.Chrome.SetSearchPromptText(next);
            if (_workbench.Chrome.Focus == PaneFocus.FileTree)
            {
                _workbench.Workspace.SetFilter(next);
            }
            else
            {
                _workbench.UpdateFindQuery();
            }

            _workbench.IsRepaintRequired = true;
            return true;
        }

        _workbench.Chrome.SetCommandText(_workbench.Chrome.CommandText + text);
        _workbench.IsRepaintRequired = true;
        return true;
    }

    private void HandleSearchPromptKey(InputEvent.KeyPressed key)
    {
        switch (key.Key)
        {
            case KeyCode.Escape:
                _workbench.Chrome.SetSearchPromptText(string.Empty);
                _workbench.FindBar.Index.Clear();
                _workbench.Workspace.SetFilter(string.Empty);
                _workbench.SetMode(_workbench.IsEditing ? SessionMode.EditNormal : SessionMode.Browse);
                return;

            case KeyCode.Backspace:
                if (_workbench.Chrome.SearchPromptText.Length > 0)
                {
                    string next = _workbench.Chrome.SearchPromptText[..^1];
                    _workbench.Chrome.SetSearchPromptText(next);
                    if (_workbench.Chrome.Focus == PaneFocus.FileTree)
                    {
                        _workbench.Workspace.SetFilter(next);
                    }
                    else
                    {
                        _workbench.UpdateFindQuery();
                    }

                    _workbench.IsRepaintRequired = true;
                }

                return;

            case KeyCode.Enter:
                _workbench.SetMode(_workbench.IsEditing ? SessionMode.EditNormal : SessionMode.Browse);
                if (_workbench.Chrome.Focus != PaneFocus.FileTree)
                {
                    _workbench.JumpToCurrentSearchMatch();
                }

                return;
        }
    }
}
