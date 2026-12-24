using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Input.Keyboard;

/// <summary>Handles keyboard scrolling, heading jumps, search cycling, and link picker in the Preview pane.</summary>
internal sealed class PreviewMode : IInputMode
{
    private readonly Workbench _workbench;
    private readonly Action<char> _startChord;

    public PreviewMode(Workbench workbench, Action<char> startChord)
    {
        ArgumentNullException.ThrowIfNull(workbench);
        ArgumentNullException.ThrowIfNull(startChord);
        _workbench = workbench;
        _startChord = startChord;
    }

    public void HandleKey(InputEvent.KeyPressed key)
    {
        bool shift = key.Modifiers.HasFlag(KeyModifiers.Shift);
        bool ctrl = key.Modifiers.HasFlag(KeyModifiers.Control);

        switch (key.Key)
        {
            case KeyCode.Space:
                _startChord(' ');
                return;

            case KeyCode.G when !shift:
                _startChord('g');
                return;

            case KeyCode.F when !shift && !ctrl:
                _startChord('f');
                return;

            case KeyCode.G when shift:
            case KeyCode.End:
                _workbench.Preview.ScrollPx = _workbench.Preview.GetMaxScrollPx();
                SyncEditorIfEnabled();
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.Home:
                _workbench.Preview.ScrollPx = 0f;
                SyncEditorIfEnabled();
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.J:
            case KeyCode.Down:
                ScrollPreviewByLines(2f);
                return;

            case KeyCode.K:
            case KeyCode.Up:
                ScrollPreviewByLines(-2f);
                return;

            case KeyCode.D when ctrl:
            case KeyCode.PageDown:
                ScrollPreviewByLines(GetHalfPageLines());
                return;

            case KeyCode.U when ctrl:
            case KeyCode.PageUp:
                ScrollPreviewByLines(-GetHalfPageLines());
                return;

            case KeyCode.Tab:
                _workbench.CycleFocus();
                return;

            case KeyCode.I:
            case KeyCode.E:
                _workbench.EnterEditor(insertMode: key.Key == KeyCode.I);
                return;

            case KeyCode.Colon:
                _workbench.SetMode(SessionMode.Command);
                _workbench.Chrome.SetCommandText(string.Empty);
                return;

            case KeyCode.Slash:
                _workbench.OpenFindBar();
                return;

            case KeyCode.N:
                _workbench.NavigateSearchMatch(forward: !shift);
                return;

            case KeyCode.LeftBracket:
                _workbench.JumpHeading(forward: false);
                return;

            case KeyCode.RightBracket:
                _workbench.JumpHeading(forward: true);
                return;

            case KeyCode.O:
                _workbench.OpenLinkPicker();
                return;

            case KeyCode.Question:
                _workbench.Dialogs.Open(new ActiveOverlay.Help());
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.Escape:
                _workbench.Preview.Selection.Clear();
                _workbench.SyncPreviewSelectionToEditor();
                _workbench.FindBar.Index.Clear();
                _workbench.SetStatus(string.Empty);
                return;
        }
    }

    public bool HandleText(string text) => false;

    private float GetHalfPageLines()
        => Math.Max(5f, (_workbench.Layout.PreviewRect.Height / (float)Math.Max(1, _workbench.Layout.CellHeightPx)) * 0.5f);

    private void ScrollPreviewByLines(float lines)
    {
        _workbench.Preview.ScrollBy(lines * _workbench.Layout.CellHeightPx);
        SyncEditorIfEnabled();
        _workbench.IsRepaintRequired = true;
    }

    private void SyncEditorIfEnabled()
    {
        if (_workbench.Appearance.SyncScroll)
        {
            _workbench.ScrollSync.SyncEditorToPreview();
        }
    }
}
