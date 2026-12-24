using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Workspace;
using EscMark.Workbench.Workspace;

namespace EscMark.Workbench.Input.Keyboard;

/// <summary>Handles keyboard input for the Help modal overlay.</summary>
internal sealed class HelpModalMode : IInputMode
{
    private readonly Workbench _workbench;

    public HelpModalMode(Workbench workbench) => _workbench = workbench;

    public void HandleKey(InputEvent.KeyPressed key)
    {
        if (key.Key is KeyCode.Escape or KeyCode.Question or KeyCode.Q or KeyCode.Enter)
        {
            _workbench.Dialogs.Close();
            _workbench.IsRepaintRequired = true;
        }
        else if (key.Key is KeyCode.Down or KeyCode.J)
        {
            _workbench.Dialogs.ScrollHelp(1);
            _workbench.IsRepaintRequired = true;
        }
        else if (key.Key is KeyCode.Up or KeyCode.K)
        {
            _workbench.Dialogs.ScrollHelp(-1);
            _workbench.IsRepaintRequired = true;
        }
    }

    public bool HandleText(string text) => false;
}

/// <summary>Handles keyboard input for the About modal overlay.</summary>
internal sealed class AboutModalMode : IInputMode
{
    private readonly Workbench _workbench;

    public AboutModalMode(Workbench workbench) => _workbench = workbench;

    public void HandleKey(InputEvent.KeyPressed key)
    {
        if (key.Key is KeyCode.Escape or KeyCode.Enter or KeyCode.Space or KeyCode.Q)
        {
            _workbench.Dialogs.Close();
            _workbench.UpdateHover(HoverState.Empty, _workbench.Chrome.CursorShape);
            _workbench.IsRepaintRequired = true;
        }
        else if (key.Key == KeyCode.C)
        {
            _workbench.CopyAboutInfo();
        }
    }

    public bool HandleText(string text) => false;
}

/// <summary>Handles keyboard shortcuts for zooming, panning, cycling, and closing the Image Viewer modal overlay.</summary>
internal sealed class ImageViewerModalMode : IInputMode
{
    private readonly Workbench _workbench;

    public ImageViewerModalMode(Workbench workbench) => _workbench = workbench;

    public void HandleKey(InputEvent.KeyPressed key)
    {
        float panStep = key.Modifiers.HasFlag(KeyModifiers.Shift) ? 140f : 48f;
        switch (key.Key)
        {
            case KeyCode.Escape:
            case KeyCode.Q:
            case KeyCode.Enter:
            case KeyCode.Space:
                _workbench.Dialogs.Close();
                _workbench.UpdateHover(HoverState.Empty, PointerCursor.Arrow);
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.Plus:
                _workbench.ZoomImageViewer(1.25f);
                return;

            case KeyCode.Minus:
                _workbench.ZoomImageViewer(0.8f);
                return;

            case KeyCode.Digit0:
            case KeyCode.F:
                _workbench.FitImageViewer();
                return;

            case KeyCode.Digit1:
                _workbench.SetImageViewerActualSize();
                return;

            case KeyCode.Left:
            case KeyCode.H:
                _workbench.PanImageViewer(panStep, 0f);
                return;

            case KeyCode.Right:
            case KeyCode.L:
                _workbench.PanImageViewer(-panStep, 0f);
                return;

            case KeyCode.Up:
            case KeyCode.K:
                _workbench.PanImageViewer(0f, panStep);
                return;

            case KeyCode.Down:
            case KeyCode.J:
                _workbench.PanImageViewer(0f, -panStep);
                return;

            case KeyCode.LeftBracket:
            case KeyCode.PageUp:
            case KeyCode.P:
                _workbench.StepImageViewer(-1);
                return;

            case KeyCode.RightBracket:
            case KeyCode.PageDown:
            case KeyCode.N:
                _workbench.StepImageViewer(1);
                return;
        }
    }

    public bool HandleText(string text) => false;
}

/// <summary>Handles keyboard input for the Unsaved Changes confirmation dialog.</summary>
internal sealed class UnsavedChangesModalMode : IInputMode
{
    private readonly Workbench _workbench;

    public UnsavedChangesModalMode(Workbench workbench) => _workbench = workbench;

    public void HandleKey(InputEvent.KeyPressed key)
    {
        if (_workbench.Dialogs.Overlay is not ActiveOverlay.UnsavedChanges unsaved)
        {
            return;
        }

        switch (key.Key)
        {
            case KeyCode.Escape:
            case KeyCode.C:
                _workbench.ResolveUnsavedChanges(unsaved, UnsavedChangesChoice.Cancel);
                return;

            case KeyCode.Left:
            case KeyCode.Tab when key.Modifiers.HasFlag(KeyModifiers.Shift):
                MoveFocus(unsaved, forward: false);
                return;

            case KeyCode.Right:
            case KeyCode.Tab:
                MoveFocus(unsaved, forward: true);
                return;

            case KeyCode.Enter:
            case KeyCode.Space:
                _workbench.ResolveUnsavedChanges(unsaved, unsaved.FocusedChoice);
                return;

            case KeyCode.S:
                _workbench.ResolveUnsavedChanges(unsaved, UnsavedChangesChoice.Save);
                return;

            case KeyCode.D:
                _workbench.ResolveUnsavedChanges(unsaved, UnsavedChangesChoice.DontSave);
                return;
        }
    }

    public bool HandleText(string text) => false;

    private void MoveFocus(ActiveOverlay.UnsavedChanges unsaved, bool forward)
    {
        UnsavedChangesChoice next = (forward, unsaved.FocusedChoice) switch
        {
            (false, UnsavedChangesChoice.Save) => UnsavedChangesChoice.Cancel,
            (false, UnsavedChangesChoice.Cancel) => UnsavedChangesChoice.DontSave,
            (false, _) => UnsavedChangesChoice.Save,
            (true, UnsavedChangesChoice.DontSave) => UnsavedChangesChoice.Cancel,
            (true, UnsavedChangesChoice.Cancel) => UnsavedChangesChoice.Save,
            _ => UnsavedChangesChoice.DontSave,
        };

        _workbench.Dialogs.UpdateOverlay(new ActiveOverlay.UnsavedChanges
        {
            DocumentName = unsaved.DocumentName,
            PendingAction = unsaved.PendingAction,
            FocusedChoice = next,
        });
        _workbench.IsRepaintRequired = true;
    }
}

/// <summary>Handles keyboard and text input for create, rename, move, and delete file action modals.</summary>
internal sealed class FileActionModalMode : IInputMode
{
    private readonly Workbench _workbench;

    public FileActionModalMode(Workbench workbench) => _workbench = workbench;

    public void HandleKey(InputEvent.KeyPressed key)
    {
        if (_workbench.Dialogs.Overlay is not ActiveOverlay.FileAction action)
        {
            return;
        }

        switch (key.Key)
        {
            case KeyCode.Escape:
                _workbench.Dialogs.Close();
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.Backspace when action.InputText.Length > 0 && action.Operation != FileOperationKind.Delete:
                _workbench.Dialogs.UpdateOverlay(new ActiveOverlay.FileAction
                {
                    Operation = action.Operation,
                    Title = action.Title,
                    Prompt = action.Prompt,
                    InputText = action.InputText[..^1],
                });
                _workbench.IsRepaintRequired = true;
                return;

            case KeyCode.Enter:
                ExecuteOperation(action);
                return;
        }
    }

    public bool HandleText(string text)
    {
        if (_workbench.Dialogs.Overlay is not ActiveOverlay.FileAction action || action.Operation == FileOperationKind.Delete)
        {
            return false;
        }

        _workbench.Dialogs.UpdateOverlay(new ActiveOverlay.FileAction
        {
            Operation = action.Operation,
            Title = action.Title,
            Prompt = action.Prompt,
            InputText = action.InputText + text,
        });
        _workbench.IsRepaintRequired = true;
        return true;
    }

    private void ExecuteOperation(ActiveOverlay.FileAction action)
    {
        FileOperationResult result = action.Operation switch
        {
            FileOperationKind.CreateFile => _workbench.Workspace.CreateFile(action.InputText),
            FileOperationKind.CreateDirectory => _workbench.Workspace.CreateDirectory(action.InputText),
            FileOperationKind.Rename => _workbench.Workspace.RenameSelected(action.InputText),
            FileOperationKind.Move => _workbench.Workspace.MoveSelected(action.InputText),
            FileOperationKind.Delete => _workbench.Workspace.DeleteSelected(),
            _ => new FileOperationResult.Failed { ErrorMessage = "Unsupported file operation." },
        };

        _workbench.Dialogs.Close();
        switch (result)
        {
            case FileOperationResult.Failed failure:
                _workbench.SetStatus(failure.ErrorMessage);
                break;

            case FileOperationResult.Succeeded { AffectedEntry: { } createdFile }:
                _workbench.OpenFile(createdFile, revealInTree: true);
                break;

            default:
                _workbench.SetStatus("File operation complete.");
                break;
        }

        _workbench.IsRepaintRequired = true;
    }
}
