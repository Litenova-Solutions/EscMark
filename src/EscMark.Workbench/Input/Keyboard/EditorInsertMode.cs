using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Documents;
using EscMark.Workbench.Input.Keyboard.Editing;

namespace EscMark.Workbench.Input.Keyboard;

/// <summary>Handles typing, navigation, and indentation while the raw markdown editor is in insert mode.</summary>
internal sealed class EditorInsertMode : IInputMode
{
    private readonly Workbench _workbench;
    private readonly MarkdownEditingHelper _editingHelper;

    public EditorInsertMode(Workbench workbench, MarkdownEditingHelper editingHelper)
    {
        ArgumentNullException.ThrowIfNull(workbench);
        ArgumentNullException.ThrowIfNull(editingHelper);
        _workbench = workbench;
        _editingHelper = editingHelper;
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
            case KeyCode.Escape:
                _workbench.SetMode(SessionMode.EditNormal);
                return;

            case KeyCode.Enter:
                if (!_editingHelper.TryHandleSmartEnter(buffer))
                {
                    buffer.Insert("\n");
                }

                _workbench.OnEditorMutated();
                return;

            case KeyCode.Tab:
                if (!_editingHelper.TryNavigateTableCell(buffer, backward: shift))
                {
                    if (shift)
                    {
                        buffer.UnindentSelection();
                    }
                    else
                    {
                        buffer.Insert("  ");
                    }
                }

                _workbench.OnEditorMutated();
                return;

            case KeyCode.Backspace:
                buffer.Backspace();
                _workbench.OnEditorMutated();
                return;

            case KeyCode.Delete:
                buffer.DeleteForward();
                _workbench.OnEditorMutated();
                return;

            case KeyCode.Left:
                buffer.MoveLeft(shift ? SelectionMode.Linear : SelectionMode.None);
                _workbench.Editor.EnsureCursorVisible();
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.Right:
                buffer.MoveRight(shift ? SelectionMode.Linear : SelectionMode.None);
                _workbench.Editor.EnsureCursorVisible();
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.Up:
                if (key.Modifiers.HasFlag(KeyModifiers.Alt))
                {
                    buffer.MoveCurrentLine(-1);
                    _workbench.OnEditorMutated();
                }
                else
                {
                    MoveVisualVertical(buffer, -1, shift);
                }

                return;

            case KeyCode.Down:
                if (key.Modifiers.HasFlag(KeyModifiers.Alt))
                {
                    buffer.MoveCurrentLine(1);
                    _workbench.OnEditorMutated();
                }
                else
                {
                    MoveVisualVertical(buffer, 1, shift);
                }

                return;

            case KeyCode.Home:
                buffer.MoveTo(new TextPosition(buffer.Cursor.Line, 0), shift ? SelectionMode.Linear : SelectionMode.None);
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.End:
                buffer.MoveTo(new TextPosition(buffer.Cursor.Line, buffer.Lines[buffer.Cursor.Line].Length), shift ? SelectionMode.Linear : SelectionMode.None);
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.PageUp:
                MoveVisualVertical(buffer, -GetPageRows(), shift);
                return;

            case KeyCode.PageDown:
                MoveVisualVertical(buffer, GetPageRows(), shift);
                return;
        }
    }

    public bool HandleText(string text)
    {
        if (_workbench.Document.Buffer is not { } buffer)
        {
            return false;
        }

        buffer.Insert(text);
        _workbench.OnEditorMutated();
        return true;
    }

    private int GetPageRows()
        => Math.Max(5, _workbench.Layout.EditorRect.Height / Math.Max(1, _workbench.Layout.CellHeightPx));

    private void MoveVisualVertical(TextBuffer buffer, int deltaRows, bool extendSelection)
    {
        _workbench.Editor.EnsureWrapUpdated();
        TextPosition target = _workbench.Document.EditorWrap.MoveVisualVertical(buffer.Cursor, deltaRows);
        buffer.MoveTo(target, extendSelection ? SelectionMode.Linear : SelectionMode.None);
        _workbench.Editor.EnsureCursorVisible();
        if (_workbench.Appearance.SyncScroll)
        {
            _workbench.ScrollSync.SyncPreviewToEditor();
        }

        _workbench.IsRepaintRequired = true;
    }
}
