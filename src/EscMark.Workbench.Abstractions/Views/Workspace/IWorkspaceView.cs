using EscMark.Workbench.Abstractions.Views.Preview;

namespace EscMark.Workbench.Abstractions.Views.Workspace;

/// <summary>
/// Read-only view of the workspace directory tree, filter query, selection, and vertical scroll state.
/// </summary>
public interface IWorkspaceView
{
    /// <summary>Canonical root directory path of the open workspace.</summary>
    string RootDirectory { get; }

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
