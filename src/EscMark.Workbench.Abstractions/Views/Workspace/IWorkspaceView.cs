using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;
using EscMark.Workbench.Abstractions.Views.StartPage;

namespace EscMark.Workbench.Abstractions.Views.Workspace;

/// <summary>
/// Read-only view of the workspace directory tree, filter query, selection, and vertical scroll state.
/// </summary>
public interface IWorkspaceView
{
    /// <summary>Canonical root directory path of the open workspace.</summary>
    string RootDirectory { get; }

    /// <summary>Whether a workspace directory is currently open.</summary>
    bool HasWorkspace { get; }

    /// <summary>Whether scanning the workspace directory hit the entry limit and was truncated.</summary>
    bool IsScanTruncated { get; }

    /// <summary>Currently active left sidebar tab.</summary>
    SidebarTab ActiveSidebarTab { get; }

    /// <summary>Recently opened file paths ordered from most recent to oldest.</summary>
    IReadOnlyList<string> RecentFiles { get; }

    /// <summary>Recently opened workspace folder paths ordered from most recent to oldest.</summary>
    IReadOnlyList<string> RecentFolders { get; }

    /// <summary>Zero-based index of the heading currently active in the outline panel, or <c>-1</c> if none.</summary>
    int ActiveOutlineHeadingIndex { get; }

    /// <summary>Current vertical scroll offset of the outline panel in physical pixels.</summary>
    int OutlineScrollOffsetPx { get; }

    /// <summary>Computed Start Page layout displayed when no workspace or document is active.</summary>
    StartPageLayout StartPage { get; }

    /// <summary>Physical-pixel bounding rectangle of the Files tab header in the sidebar.</summary>
    PaneRect FilesTabBounds { get; }

    /// <summary>Physical-pixel bounding rectangle of the Outline tab header in the sidebar.</summary>
    PaneRect OutlineTabBounds { get; }

    /// <summary>Active file tree filter query, or empty when unfiltered.</summary>
    string FilterQuery { get; }

    /// <summary>Flattened visible rows currently displayed in the file tree sidebar.</summary>
    IReadOnlyList<FileTreeNode> VisibleNodes { get; }

    /// <summary>Zero-based index of the selected row in <see cref="VisibleNodes"/>, or <c>-1</c> if none.</summary>
    int SelectedIndex { get; }

    /// <summary>Identifier of the selected file or directory entry, or <see langword="null"/> if none.</summary>
    FileEntryId? SelectedEntry { get; }

    /// <summary>Current vertical scroll offset of the file tree in physical pixels.</summary>
    int ScrollOffsetPx { get; }

    /// <summary>Whether the user is currently dragging the file tree scrollbar thumb.</summary>
    bool IsScrollbarDragging { get; }

    /// <summary>Computes vertical scrollbar track and thumb geometry for the file tree pane.</summary>
    ScrollbarGeometry? ComputeScrollbarGeometry();

    /// <summary>Returns the display path of <paramref name="entry"/> relative to <see cref="RootDirectory"/>.</summary>
    /// <param name="entry">Workspace entry identifier.</param>
    string GetRelativePath(FileEntryId entry);
}
