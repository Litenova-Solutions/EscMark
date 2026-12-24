using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Dialogs;

namespace EscMark.Workbench.Commands;

/// <summary>Handles informational modal dialog commands (Help and About).</summary>
internal sealed class DialogCommandHandler : ICommandHandler
{
    private readonly Workbench _workbench;

    public DialogCommandHandler(Workbench workbench)
    {
        ArgumentNullException.ThrowIfNull(workbench);
        _workbench = workbench;
    }

    public Type CommandCategory => typeof(DialogCommand);

    public void Handle(WorkbenchCommand command)
    {
        switch (command)
        {
            case DialogCommand.ShowHelp:
                if (_workbench.Dialogs.Overlay is ActiveOverlay.Help)
                {
                    _workbench.Dialogs.Close();
                }
                else
                {
                    _workbench.Dialogs.Open(new ActiveOverlay.Help());
                }

                break;

            case DialogCommand.ShowAbout:
                HoverState current = _workbench.Chrome.Hover;
                _workbench.UpdateHover(
                    new HoverState
                    {
                        MenuId = current.MenuId,
                        DropdownItemIndex = current.DropdownItemIndex,
                        SubmenuItemIndex = current.SubmenuItemIndex,
                        PreviewWidthItemIndex = current.PreviewWidthItemIndex,
                        Button = current.Button,
                        WindowButton = current.WindowButton,
                        Scrollbar = current.Scrollbar,
                        LinkUrl = current.LinkUrl,
                        CodeBlockCopyId = current.CodeBlockCopyId,
                        CodeBlockScrollbarId = current.CodeBlockScrollbarId,
                        EditorTableId = current.EditorTableId,
                        EditorTableFormatButtonId = current.EditorTableFormatButtonId,
                        UnsavedChoice = current.UnsavedChoice,
                        FindBarControl = current.FindBarControl,
                        AboutButton = null,
                    },
                    _workbench.Chrome.CursorShape);
                if (_workbench.Dialogs.Overlay is ActiveOverlay.About)
                {
                    _workbench.Dialogs.Close();
                }
                else
                {
                    _workbench.Dialogs.Open(new ActiveOverlay.About());
                }

                break;

            case DialogCommand.ShowImageViewer:
                if (_workbench.Dialogs.Overlay is ActiveOverlay.ImageViewer)
                {
                    _workbench.Dialogs.Close();
                }
                else
                {
                    _workbench.OpenFirstLocalImageViewer();
                }

                break;
        }
    }
}
