using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Workspace;

namespace EscMark.Workbench.Commands;

/// <summary>Handles document lifecycle, editing, formatting, tab, export, and table-formatting commands.</summary>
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

            case DocumentCommand.NewUntitled:
                _workbench.NewUntitledDocument();
                break;

            case DocumentCommand.OpenFile:
                _workbench.EmitEffect(new HostEffect.RequestOpenFileDialog
                {
                    InitialDirectory = _workbench.GetInitialDialogDirectory(),
                });
                break;

            case DocumentCommand.OpenFolder:
                _workbench.EmitEffect(new HostEffect.RequestOpenFolderDialog
                {
                    InitialDirectory = _workbench.GetInitialDialogDirectory(),
                });
                break;

            case DocumentCommand.OpenRecentFile recentFile:
                _workbench.OpenExternalFile(recentFile.FilePath);
                break;

            case DocumentCommand.OpenRecentFolder recentFolder:
                _workbench.OpenWorkspaceFolder(recentFolder.FolderPath);
                break;

            case DocumentCommand.FindFile:
                _workbench.OpenFileFinder();
                break;

            case DocumentCommand.Save:
                _workbench.SaveActiveDocument();
                break;

            case DocumentCommand.SaveAs:
                _workbench.SaveAsActiveDocument();
                break;

            case DocumentCommand.Reload:
                _workbench.ReloadActiveDocument();
                break;

            case DocumentCommand.CloseTab closeTab:
                _workbench.RequestCloseTab(closeTab.TabIndex);
                break;

            case DocumentCommand.SelectTab selectTab:
                _workbench.SelectTab(selectTab.TabIndex);
                break;

            case DocumentCommand.NextTab:
                _workbench.CycleTab(1);
                break;

            case DocumentCommand.PreviousTab:
                _workbench.CycleTab(-1);
                break;

            case DocumentCommand.ExportHtml:
                _workbench.RequestExport(ExportFormat.Html);
                break;

            case DocumentCommand.ExportPdf:
                _workbench.RequestExport(ExportFormat.Pdf);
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
                if (_workbench.Document.HasOpenDocument)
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

            case DocumentCommand.FormatBold:
                _workbench.ApplyMarkdownFormatting("**", "**", "bold");
                break;

            case DocumentCommand.FormatItalic:
                _workbench.ApplyMarkdownFormatting("*", "*", "italic");
                break;

            case DocumentCommand.FormatInlineCode:
                _workbench.ApplyMarkdownFormatting("`", "`", "code");
                break;

            case DocumentCommand.InsertLink:
                _workbench.InsertMarkdownLink();
                break;
        }
    }
}
