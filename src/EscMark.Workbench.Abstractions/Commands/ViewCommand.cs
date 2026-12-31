using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Workspace;
using EscMark.Workbench.Abstractions.Settings;

namespace EscMark.Workbench.Abstractions.Commands;

/// <summary>
/// Closed union of commands controlling layout modes, pane visibility, typography zoom, and search.
/// </summary>
public abstract class ViewCommand : WorkbenchCommand
{
    /// <summary>Initializes a view command.</summary>
    protected ViewCommand()
    {
    }

    /// <summary>Start in-document search.</summary>
    public sealed class Find : ViewCommand;

    /// <summary>Toggle between preview and editor modes.</summary>
    public sealed class ToggleEditMode : ViewCommand;

    /// <summary>Switch the primary document layout mode.</summary>
    public sealed class SetViewMode : ViewCommand
    {
        /// <summary>Target view mode.</summary>
        public required ViewMode Mode { get; init; }
    }

    /// <summary>Set the Preview reading column width percentage.</summary>
    public sealed class SetPreviewWidth : ViewCommand
    {
        /// <summary>Target width percentage (50 to 100).</summary>
        public required int Percent { get; init; }
    }

    /// <summary>Increase font size.</summary>
    public sealed class ZoomIn : ViewCommand;

    /// <summary>Decrease font size.</summary>
    public sealed class ZoomOut : ViewCommand;

    /// <summary>Reset font size to default.</summary>
    public sealed class ZoomReset : ViewCommand;

    /// <summary>Toggle the workspace file tree sidebar.</summary>
    public sealed class ToggleTree : ViewCommand;

    /// <summary>Show or hide the top menu bar.</summary>
    public sealed class ToggleMenuBar : ViewCommand;

    /// <summary>Show or hide line numbers in both editor and preview panes.</summary>
    public sealed class ToggleLineNumbers : ViewCommand;

    /// <summary>Toggle soft word wrapping inside the raw markdown editor.</summary>
    public sealed class ToggleWordWrap : ViewCommand;

    /// <summary>Toggle horizontally scrollable non-wrapping table blocks in the raw markdown editor.</summary>
    public sealed class ToggleScrollEditorTables : ViewCommand;

    /// <summary>Toggle synchronized scrolling between Editor and Preview in split modes.</summary>
    public sealed class ToggleSyncScrolling : ViewCommand;

    /// <summary>Toggle GitHub-style scaled headings (larger H1-H3 with dividers).</summary>
    public sealed class ToggleScaledHeadings : ViewCommand;

    /// <summary>Toggle asynchronous loading of remote HTTP/HTTPS images in Preview.</summary>
    public sealed class ToggleLoadRemoteImages : ViewCommand;

    /// <summary>Open the Find Bar with the replace row expanded.</summary>
    public sealed class FindAndReplace : ViewCommand;

    /// <summary>Open the workspace-wide text search modal.</summary>
    public sealed class SearchWorkspace : ViewCommand;

    /// <summary>Toggle visibility of the heading outline panel in the sidebar.</summary>
    public sealed class ToggleOutline : ViewCommand;

    /// <summary>Toggle automatic light/dark theme switching based on the OS preference.</summary>
    public sealed class ToggleFollowSystemTheme : ViewCommand;

    /// <summary>Switch the active left sidebar tab.</summary>
    public sealed class SetSidebarTab : ViewCommand
    {
        /// <summary>Target sidebar tab to activate.</summary>
        public required SidebarTab Tab { get; init; }
    }
}
