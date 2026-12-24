using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Documents;

namespace EscMark.Workbench.Input.Keyboard;

/// <summary>Handles Vim normal-mode navigation and editing commands in the raw markdown editor.</summary>
internal sealed class EditorNormalMode : IInputMode
{
    private readonly Workbench _workbench;
    private readonly Action<char> _startChord;

    public EditorNormalMode(Workbench workbench, Action<char> startChord)
    {
        ArgumentNullException.ThrowIfNull(workbench);
        ArgumentNullException.ThrowIfNull(startChord);
        _workbench = workbench;
        _startChord = startChord;
    }

    public void HandleKey(InputEvent.KeyPressed key)
    {
        if (_workbench.Document.Buffer is not { } buffer)
        {
            return;
        }

        bool shift = key.Modifiers.HasFlag(KeyModifiers.Shift);

        switch (key.Key)
        {
            case KeyCode.Space:
                _startChord(' ');
                return;

            case KeyCode.G when !shift:
                _startChord('g');
                return;

            case KeyCode.D when !shift:
                _startChord('d');
                return;

            case KeyCode.F when !shift:
                _startChord('f');
                return;

            case KeyCode.I:
                _workbench.SetMode(SessionMode.EditInsert);
                return;

            case KeyCode.A when !shift:
                buffer.MoveRight();
                _workbench.SetMode(SessionMode.EditInsert);
                return;

            case KeyCode.A when shift:
                buffer.MoveTo(new TextPosition(buffer.Cursor.Line, buffer.Lines[buffer.Cursor.Line].Length));
                _workbench.SetMode(SessionMode.EditInsert);
                return;

            case KeyCode.O when !shift:
                buffer.MoveTo(new TextPosition(buffer.Cursor.Line, buffer.Lines[buffer.Cursor.Line].Length));
                buffer.Insert("\n");
                _workbench.SetMode(SessionMode.EditInsert);
                _workbench.OnEditorMutated();
                return;

            case KeyCode.H:
            case KeyCode.Left:
                buffer.MoveLeft(shift ? SelectionMode.Linear : SelectionMode.None);
                _workbench.Editor.EnsureCursorVisible();
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.L:
            case KeyCode.Right:
                buffer.MoveRight(shift ? SelectionMode.Linear : SelectionMode.None);
                _workbench.Editor.EnsureCursorVisible();
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.J:
            case KeyCode.Down:
                MoveVisualVertical(buffer, 1, shift);
                return;

            case KeyCode.K:
            case KeyCode.Up:
                MoveVisualVertical(buffer, -1, shift);
                return;

            case KeyCode.Home:
                buffer.MoveTo(new TextPosition(buffer.Cursor.Line, 0), shift ? SelectionMode.Linear : SelectionMode.None);
                _workbench.Editor.EnsureCursorVisible();
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.End:
                buffer.MoveTo(new TextPosition(buffer.Cursor.Line, buffer.Lines[buffer.Cursor.Line].Length), shift ? SelectionMode.Linear : SelectionMode.None);
                _workbench.Editor.EnsureCursorVisible();
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.PageUp:
                MoveVisualVertical(buffer, -Math.Max(5, _workbench.Layout.EditorRect.Height / Math.Max(1, _workbench.Layout.CellHeightPx)), shift);
                return;

            case KeyCode.PageDown:
                MoveVisualVertical(buffer, Math.Max(5, _workbench.Layout.EditorRect.Height / Math.Max(1, _workbench.Layout.CellHeightPx)), shift);
                return;

            case KeyCode.G when shift:
                buffer.MoveTo(new TextPosition(buffer.LineCount - 1, 0));
                _workbench.Editor.EnsureCursorVisible();
                SyncPreviewIfEnabled();
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.X:
                buffer.DeleteForward();
                _workbench.OnEditorMutated();
                return;

            case KeyCode.U:
                if (buffer.Undo())
                {
                    _workbench.OnEditorMutated();
                }

                return;

            case KeyCode.Colon:
                _workbench.SetMode(SessionMode.Command);
                _workbench.Chrome.SetCommandText(string.Empty);
                return;

            case KeyCode.Slash:
                _workbench.OpenFindBar();
                return;

            case KeyCode.Question:
                _workbench.Dialogs.Open(new ActiveOverlay.Help());
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.Tab:
                _workbench.CycleFocus();
                return;

            case KeyCode.Escape:
                buffer.Selection = null;
                _workbench.SetStatus(string.Empty);
                return;
        }
    }

    public bool HandleText(string text) => false;

    private void MoveVisualVertical(TextBuffer buffer, int deltaRows, bool extendSelection)
    {
        _workbench.Editor.EnsureWrapUpdated();
        TextPosition target = _workbench.Document.EditorWrap.MoveVisualVertical(buffer.Cursor, deltaRows);
        buffer.MoveTo(target, extendSelection ? SelectionMode.Linear : SelectionMode.None);
        _workbench.Editor.EnsureCursorVisible();
        SyncPreviewIfEnabled();
        _workbench.IsRepaintRequired = true;
    }

    private void SyncPreviewIfEnabled()
    {
        if (_workbench.Appearance.SyncScroll)
        {
            _workbench.ScrollSync.SyncPreviewToEditor();
        }
    }
}
