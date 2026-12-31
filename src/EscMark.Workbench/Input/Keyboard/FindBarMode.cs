using EscMark.Workbench.Abstractions.Input;

namespace EscMark.Workbench.Input.Keyboard;

/// <summary>Handles keyboard input while the floating Find Bar query or replace field is focused.</summary>
internal sealed class FindBarMode : IInputMode
{
    private readonly Workbench _workbench;

    public FindBarMode(Workbench workbench)
    {
        ArgumentNullException.ThrowIfNull(workbench);
        _workbench = workbench;
    }

    public void HandleKey(InputEvent.KeyPressed key)
    {
        bool shift = key.Modifiers.HasFlag(KeyModifiers.Shift);
        bool ctrl = key.Modifiers.HasFlag(KeyModifiers.Control);
        bool alt = key.Modifiers.HasFlag(KeyModifiers.Alt);

        if (ctrl && key.Key == KeyCode.F)
        {
            _workbench.FindBar.SetInputFocused(true);
            _workbench.IsRepaintRequired = true;
            return;
        }

        if (ctrl && key.Key == KeyCode.H)
        {
            if (!_workbench.FindBar.IsReplaceOpen)
            {
                _workbench.FindBar.OpenReplace(focusQuery: false);
            }
            else
            {
                _workbench.FindBar.SetReplaceFocused(!_workbench.FindBar.IsReplaceFocused);
                if (!_workbench.FindBar.IsReplaceFocused)
                {
                    _workbench.FindBar.SetInputFocused(true);
                }
            }

            _workbench.IsRepaintRequired = true;
            return;
        }

        if (alt && key.Key == KeyCode.C)
        {
            _workbench.FindBar.ToggleMatchCase(_workbench.Document.Layout, _workbench.Document.Buffer);
            _workbench.JumpToCurrentSearchMatch();
            _workbench.IsRepaintRequired = true;
            return;
        }

        if (alt && key.Key == KeyCode.R)
        {
            _workbench.FindBar.ToggleUseRegex(_workbench.Document.Layout, _workbench.Document.Buffer);
            _workbench.JumpToCurrentSearchMatch();
            _workbench.IsRepaintRequired = true;
            return;
        }

        switch (key.Key)
        {
            case KeyCode.Escape:
                _workbench.CloseFindBar();
                return;

            case KeyCode.Tab when _workbench.FindBar.IsReplaceOpen:
                if (_workbench.FindBar.IsReplaceFocused)
                {
                    _workbench.FindBar.SetInputFocused(true);
                }
                else
                {
                    _workbench.FindBar.SetReplaceFocused(true);
                }

                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.Backspace:
                if (_workbench.FindBar.IsReplaceFocused)
                {
                    if (_workbench.FindBar.ReplaceText.Length > 0)
                    {
                        _workbench.FindBar.SetReplaceText(_workbench.FindBar.ReplaceText[..^1]);
                        _workbench.IsRepaintRequired = true;
                    }
                }
                else if (_workbench.Chrome.SearchPromptText.Length > 0)
                {
                    _workbench.Chrome.SetSearchPromptText(_workbench.Chrome.SearchPromptText[..^1]);
                    _workbench.UpdateFindQuery();
                }

                return;

            case KeyCode.Enter:
                if (_workbench.FindBar.IsReplaceFocused)
                {
                    if (ctrl && alt)
                    {
                        _workbench.ReplaceAllMatches();
                    }
                    else
                    {
                        _workbench.ReplaceCurrentMatch();
                    }
                }
                else
                {
                    _workbench.NavigateSearchMatch(forward: !shift);
                }

                return;
        }
    }

    public bool HandleText(string text)
    {
        if (_workbench.FindBar.IsReplaceFocused)
        {
            _workbench.FindBar.SetReplaceText(_workbench.FindBar.ReplaceText + text);
            _workbench.IsRepaintRequired = true;
            return true;
        }

        _workbench.Chrome.SetSearchPromptText(_workbench.Chrome.SearchPromptText + text);
        _workbench.UpdateFindQuery();
        return true;
    }
}
