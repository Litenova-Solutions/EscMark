using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Workspace;

namespace EscMark.Workbench.Commands;

/// <summary>Handles document lifecycle, editing, clipboard, and table-formatting commands.</summary>
internal sealed class DocumentCommandHandler : ICommandHandler
{
    private readonly Workbench _workbench;

    public DocumentCommandHandler(Workbench workbench)
    {
        ArgumentNullException.ThrowIfNull(workbench);
        _workbench = workbench;
    }

    public Type CommandCategory => typeof(DocumentCommand);

    public void Handle(WorkbenchCommand command)
    {
        switch (command)
        {
            case DocumentCommand.NewFile:
                _workbench.StartFileAction(FileOperationKind.CreateFile, "New Markdown File", "Relative path (e.g. notes/todo.md):", string.Empty);
                break;

            case DocumentCommand.FindFile:
                _workbench.OpenFileFinder();
                break;

            case DocumentCommand.Save:
                _workbench.SaveActiveDocument();
                break;

            case DocumentCommand.Reload:
                _workbench.ReloadActiveDocument();
                break;

            case DocumentCommand.Undo:
                if (_workbench.Document.Buffer?.Undo() == true)
                {
                    _workbench.OnEditorMutated();
                }

                break;

            case DocumentCommand.Redo:
                if (_workbench.Document.Buffer?.Redo() == true)
                {
                    _workbench.OnEditorMutated();
                }

                break;

            case DocumentCommand.Copy:
                _workbench.CopyActiveSelection();
                break;

            case DocumentCommand.Paste:
                if (_workbench.Document.ActiveFile is not null)
                {
                    if (_workbench.Appearance.ViewMode == ViewMode.Preview)
                    {
                        _workbench.SetViewMode(ViewMode.SplitHorizontal, insertMode: true);
                    }
                    else if (_workbench.Chrome.Mode != SessionMode.EditInsert)
                    {
                        _workbench.SetMode(SessionMode.EditInsert);
                    }

                    _workbench.EmitEffect(new HostEffect.RequestPaste());
                }

                break;

            case DocumentCommand.FormatTables:
                _workbench.FormatTablesInEditor();
                break;
        }
    }
}
