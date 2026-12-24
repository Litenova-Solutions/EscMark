namespace EscMark.Workbench.Abstractions.Views.Workspace;

/// <summary>
/// Distinguishes directories from markdown documents in the workspace tree.
/// </summary>
public enum FileEntryKind : byte
{
    /// <summary>A workspace directory that may be expanded or collapsed.</summary>
    Directory = 0,

    /// <summary>A readable markdown document.</summary>
    MarkdownFile = 1,
}
