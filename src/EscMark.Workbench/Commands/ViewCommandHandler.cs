using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Workspace;

namespace EscMark.Workbench.Commands;

/// <summary>Handles view mode, pane visibility, layout, zoom, outline, theme-follow, and search commands.</summary>
internal sealed class ViewCommandHandler : ICommandHandler
{
    private readonly Workbench _workbench;

    public ViewCommandHandler(Workbench workbench)
    {
        ArgumentNullException.ThrowIfNull(workbench);
        _workbench = workbench;
    }

    public Type CommandCategory => typeof(ViewCommand);

    public void Handle(WorkbenchCommand command)
    {
        switch (command)
        {
            case ViewCommand.Find:
                _workbench.OpenFindBar();
                break;

            case ViewCommand.FindAndReplace:
                _workbench.OpenFindAndReplace();
                break;

            case ViewCommand.SearchWorkspace:
                _workbench.OpenWorkspaceSearch();
                break;

            case ViewCommand.ToggleEditMode:
                _workbench.SetViewMode(
                    _workbench.Appearance.ViewMode == ViewMode.Preview ? ViewMode.SplitHorizontal : ViewMode.Preview,
                    insertMode: _workbench.Appearance.ViewMode == ViewMode.Preview);
                break;

            case ViewCommand.SetViewMode setMode:
                if (setMode.Mode == ViewMode.Preview)
                {
                    _workbench.SetViewMode(ViewMode.Preview, insertMode: false);
                }
                else if (setMode.Mode is ViewMode.SplitHorizontal or ViewMode.SplitVertical
                    && _workbench.Appearance.ViewMode == setMode.Mode)
                {
                    _workbench.ResetSplitRatio();
                }
                else
                {
                    _workbench.SetViewMode(setMode.Mode, insertMode: true);
                }

                break;

            case ViewCommand.SetPreviewWidth setWidth:
                _workbench.Appearance.SetPreviewWidthPercent(setWidth.Percent);
                _workbench.RewrapAndRebuildLayout();
                _workbench.EmitPersistSettings();
                _workbench.SetStatus($"Preview width: {_workbench.Appearance.PreviewWidthPercent}%");
                break;

            case ViewCommand.ZoomIn:
                _workbench.EmitEffect(new HostEffect.AdjustZoom { DeltaPoints = 1 });
                break;

            case ViewCommand.ZoomOut:
                _workbench.EmitEffect(new HostEffect.AdjustZoom { DeltaPoints = -1 });
                break;

            case ViewCommand.ZoomReset:
                _workbench.EmitEffect(new HostEffect.AdjustZoom { DeltaPoints = 0 });
                break;

            case ViewCommand.ToggleTree:
                _workbench.Appearance.ToggleFileTree();
                _workbench.RewrapAndRebuildLayout();
                _workbench.EmitPersistSettings();
                break;

            case ViewCommand.ToggleOutline:
                bool showOutline = _workbench.Appearance.ToggleShowOutline();
                if (showOutline)
                {
                    _workbench.Appearance.Display.ShowFileTree = true;
                    _workbench.Workspace.SetSidebarTab(SidebarTab.Outline);
                    _workbench.SyncOutlineActiveHeading();
                }
                else if (_workbench.Workspace.ActiveSidebarTab == SidebarTab.Outline)
                {
                    _workbench.Workspace.SetSidebarTab(SidebarTab.Files);
                }

                _workbench.RewrapAndRebuildLayout();
                _workbench.EmitPersistSettings();
                _workbench.SetStatus(showOutline ? "Document Outline: On" : "Document Outline: Off");
                break;

            case ViewCommand.SetSidebarTab setTab:
                _workbench.Workspace.SetSidebarTab(setTab.Tab);
                if (setTab.Tab == SidebarTab.Outline)
                {
                    _workbench.SyncOutlineActiveHeading();
                }

                _workbench.IsRepaintRequired = true;
                break;

            case ViewCommand.ToggleFollowSystemTheme:
                bool follow = _workbench.Appearance.ToggleFollowSystemTheme();
                _workbench.EmitPersistSettings();
                _workbench.RefreshChrome();
                _workbench.SetStatus(follow ? "Follow system theme: On" : "Follow system theme: Off");
                break;

            case ViewCommand.ToggleMenuBar:
                if (_workbench.Appearance.ToggleMenuBar())
                {
                    _workbench.RewrapAndRebuildLayout();
                    _workbench.EmitPersistSettings();
                }

                break;

            case ViewCommand.ToggleLineNumbers:
                _workbench.Appearance.ToggleLineNumbers();
                _workbench.RewrapAndRebuildLayout();
                _workbench.EmitPersistSettings();
                break;

            case ViewCommand.ToggleWordWrap:
                _workbench.Appearance.ToggleWordWrap();
                _workbench.Editor.EnsureWrapUpdated();
                _workbench.ClampAllScrolls();
                _workbench.EmitPersistSettings();
                break;

            case ViewCommand.ToggleScrollEditorTables:
                bool scrollTables = _workbench.Appearance.ToggleScrollEditorTables();
                _workbench.Editor.EnsureWrapUpdated();
                _workbench.Editor.ClampScroll();
                _workbench.RefreshChrome();
                _workbench.EmitPersistSettings();
                _workbench.SetStatus(scrollTables ? "Scrollable editor tables: On" : "Scrollable editor tables: Off");
                break;

            case ViewCommand.ToggleSyncScrolling:
                _workbench.Appearance.ToggleSyncScroll();
                _workbench.EmitPersistSettings();
                break;

            case ViewCommand.ToggleScaledHeadings:
                _workbench.Appearance.ToggleScaledHeadings();
                _workbench.RewrapAndRebuildLayout();
                _workbench.EmitPersistSettings();
                break;

            case ViewCommand.ToggleLoadRemoteImages:
                bool loadRemote = _workbench.Appearance.ToggleLoadRemoteImages();
                _workbench.OnRemoteImagesSettingChanged(loadRemote);
                _workbench.EmitPersistSettings();
                break;
        }
    }
}
