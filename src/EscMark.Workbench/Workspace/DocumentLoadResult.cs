using EscMark.Workbench.Abstractions.Views.Workspace;

namespace EscMark.Workbench.Workspace;

/// <summary>
/// Closed result union returned by <see cref="DocumentStorage.Load"/>.
/// </summary>
internal abstract class DocumentLoadResult
{
    private DocumentLoadResult()
    {
    }

    /// <summary>File loaded successfully within size limits.</summary>
    internal sealed class Loaded : DocumentLoadResult
    {
        public required FileEntryId Id { get; init; }
        public required string Content { get; init; }
        public required long SizeBytes { get; init; }
    }

    /// <summary>File exceeded the configured maximum byte size limit.</summary>
    internal sealed class TooLarge : DocumentLoadResult
    {
        public required FileEntryId Id { get; init; }
        public required long ActualBytes { get; init; }
        public required long MaxAllowedBytes { get; init; }
    }

    /// <summary>File could not be read due to missing entry or I/O error.</summary>
    internal sealed class ReadFailed : DocumentLoadResult
    {
        public required FileEntryId Id { get; init; }
        public required string Reason { get; init; }
    }
}
