using EscMark.Workbench.Abstractions.Views.Workspace;

namespace EscMark.Workbench.Workspace;

/// <summary>
/// Closed result union returned by <see cref="DocumentStorage.Save"/>.
/// </summary>
internal abstract class DocumentSaveResult
{
    private DocumentSaveResult()
    {
    }

    /// <summary>Document saved successfully.</summary>
    internal sealed class Saved : DocumentSaveResult
    {
        public required FileEntryId Id { get; init; }
    }

    /// <summary>Document save failed due to an I/O or authorization error.</summary>
    internal sealed class Failed : DocumentSaveResult
    {
        public required FileEntryId Id { get; init; }
        public required string ErrorMessage { get; init; }
    }
}
