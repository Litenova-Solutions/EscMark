using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Workspace;

namespace EscMark.Workbench.Input.Keyboard;

/// <summary>Handles keyboard navigation and file operations while the file tree pane is focused.</summary>
internal sealed class FileTreeMode : IInputMode
{
    private readonly Workbench _workbench;
    private readonly Action<char> _startChord;

    public FileTreeMode(Workbench workbench, Action<char> startChord)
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
                _workbench.Workspace.SelectLast();
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.Home:
                _workbench.Workspace.SelectFirst();
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.PageDown:
                _workbench.Workspace.MoveSelection(Math.Max(5, _workbench.Layout.FileTreeRect.Height / Math.Max(1, _workbench.Layout.CellHeightPx)));
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.PageUp:
                _workbench.Workspace.MoveSelection(-Math.Max(5, _workbench.Layout.FileTreeRect.Height / Math.Max(1, _workbench.Layout.CellHeightPx)));
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.J:
            case KeyCode.Down:
                _workbench.Workspace.MoveSelection(1);
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.K:
            case KeyCode.Up:
                _workbench.Workspace.MoveSelection(-1);
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.H:
            case KeyCode.Left:
            case KeyCode.Backspace:
                _workbench.Workspace.CollapseSelected();
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.L:
            case KeyCode.Right:
                _workbench.Workspace.ExpandSelected();
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.Enter:
                if (_workbench.Workspace.SelectedNode is { } node)
                {
                    if (node.Kind == FileEntryKind.Directory)
                    {
                        _workbench.Workspace.ToggleDirectory(node.Id);
                    }
                    else
                    {
                        _workbench.RequestOpenFile(node.Id, revealInTree: false);
                    }

                    _workbench.IsRepaintRequired = true;
                }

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
                _workbench.SetMode(SessionMode.Search);
                _workbench.Chrome.SetSearchPromptText(string.Empty);
                return;

            case KeyCode.Question:
                _workbench.Dialogs.Open(new ActiveOverlay.Help());
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.Escape:
                _workbench.Workspace.SetFilter(string.Empty);
                _workbench.SetStatus(string.Empty);
                return;

            case KeyCode.A when !shift:
                _workbench.StartFileAction(FileOperationKind.CreateFile, "New Markdown File", "Relative path (e.g. notes/todo.md):", string.Empty);
                return;

            case KeyCode.A when shift:
                _workbench.StartFileAction(FileOperationKind.CreateDirectory, "New Directory", "Directory name:", string.Empty);
                return;

            case KeyCode.R:
                if (_workbench.Workspace.SelectedNode is { } renameNode)
                {
                    _workbench.StartFileAction(FileOperationKind.Rename, "Rename", "New name:", renameNode.Name);
                }

                return;

            case KeyCode.M:
                if (_workbench.Workspace.SelectedNode is { } moveNode)
                {
                    _workbench.StartFileAction(FileOperationKind.Move, "Move", "New workspace-relative path:", _workbench.Workspace.GetRelativePath(moveNode.Id));
                }

                return;

            case KeyCode.D when !ctrl:
                if (_workbench.Workspace.SelectedNode is { } delNode)
                {
                    _workbench.StartFileAction(FileOperationKind.Delete, "Delete Item", $"Delete '{delNode.Name}'? Press Enter to confirm.", string.Empty);
                }

                return;
        }
    }

    public bool HandleText(string text) => false;
}
