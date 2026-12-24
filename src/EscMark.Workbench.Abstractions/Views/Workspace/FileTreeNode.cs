namespace EscMark.Workbench.Abstractions.Views.Workspace;

/// <summary>
/// A visible row in the flattened workspace file tree.
/// </summary>
public sealed class FileTreeNode
{
    /// <summary>Canonical full path identifier.</summary>
    public required FileEntryId Id { get; init; }

    /// <summary>Display name of the file or directory.</summary>
    public required string Name { get; init; }

    /// <summary>Whether the node is a directory or markdown file.</summary>
    public required FileEntryKind Kind { get; init; }

    /// <summary>Zero-based nesting depth relative to the workspace root.</summary>
    public required int Depth { get; init; }

    /// <summary>Whether a directory node is currently expanded.</summary>
    public required bool IsExpanded { get; init; }
}
