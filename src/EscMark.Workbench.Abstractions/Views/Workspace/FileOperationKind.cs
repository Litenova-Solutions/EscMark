namespace EscMark.Workbench.Abstractions.Views.Workspace;

/// <summary>
/// File management operations initiated from the workspace file tree.
/// </summary>
public enum FileOperationKind : byte
{
    /// <summary>Create a new markdown file (supporting nested relative paths).</summary>
    CreateFile = 0,

    /// <summary>Create a new directory.</summary>
    CreateDirectory = 1,

    /// <summary>Rename the selected file or directory.</summary>
    Rename = 2,

    /// <summary>Move the selected file or directory to a new relative path.</summary>
    Move = 3,

    /// <summary>Delete the selected file or directory after confirmation.</summary>
    Delete = 4,
}
