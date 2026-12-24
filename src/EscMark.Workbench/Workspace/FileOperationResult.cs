using EscMark.Workbench.Abstractions.Views.Workspace;

namespace EscMark.Workbench.Workspace;

/// <summary>
/// Closed result union returned by workspace file and directory mutation operations.
/// </summary>
internal abstract class FileOperationResult
{
    private FileOperationResult()
    {
    }

    /// <summary>File or directory operation succeeded.</summary>
    internal sealed class Succeeded : FileOperationResult
    {
        public FileEntryId? AffectedEntry { get; init; }
    }

    /// <summary>File or directory operation failed validation or I/O.</summary>
    internal sealed class Failed : FileOperationResult
    {
        public required string ErrorMessage { get; init; }
    }
}
