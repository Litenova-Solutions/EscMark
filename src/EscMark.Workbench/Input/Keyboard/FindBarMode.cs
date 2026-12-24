using EscMark.Workbench.Abstractions.Input;

namespace EscMark.Workbench.Input.Keyboard;

/// <summary>Handles keyboard input while the floating Find Bar text field is focused.</summary>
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

        if (ctrl && key.Key == KeyCode.F)
        {
            _workbench.FindBar.SetInputFocused(true);
            return;
        }

        switch (key.Key)
        {
            case KeyCode.Escape:
                _workbench.CloseFindBar();
                return;

            case KeyCode.Backspace:
                if (_workbench.Chrome.SearchPromptText.Length > 0)
                {
                    _workbench.Chrome.SetSearchPromptText(_workbench.Chrome.SearchPromptText[..^1]);
                    _workbench.UpdateFindQuery();
                }

                return;

            case KeyCode.Enter:
                _workbench.NavigateSearchMatch(forward: !shift);
                return;
        }
    }

    public bool HandleText(string text)
    {
        _workbench.Chrome.SetSearchPromptText(_workbench.Chrome.SearchPromptText + text);
        _workbench.UpdateFindQuery();
        return true;
    }
}
