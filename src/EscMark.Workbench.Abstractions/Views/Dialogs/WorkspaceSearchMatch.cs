using EscMark.Workbench.Abstractions.Views.Workspace;

namespace EscMark.Workbench.Abstractions.Views.Dialogs;

/// <summary>
/// Represents a single search hit returned by the workspace-wide text search modal.
/// </summary>
public sealed class WorkspaceSearchMatch
{
    /// <summary>Identifier of the workspace file containing the match.</summary>
    public required FileEntryId FileId { get; init; }

    /// <summary>Path of the matched file relative to the workspace root.</summary>
    public required string RelativePath { get; init; }

    /// <summary>One-based line number of the match within the file.</summary>
    public required int LineNumber { get; init; }

    /// <summary>One-based column number of the match within the line.</summary>
    public required int Column { get; init; }

    /// <summary>Single-line text snippet containing the match.</summary>
    public required string LinePreview { get; init; }
}
