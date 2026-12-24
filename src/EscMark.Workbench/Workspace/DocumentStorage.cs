using System.Text;
using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Workspace;
using EscMark.Workbench.Diagnostics;
using EscMark.Workbench.Platform;

namespace EscMark.Workbench.Workspace;

/// <summary>
/// Reads and writes workspace markdown files with a maximum size guard and closed result unions.
/// Directory change watching is separated into <see cref="IDirectoryWatcherFactory"/>.
/// </summary>
internal sealed class DocumentStorage
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private readonly long _maxFileSizeBytes;
    private readonly IFileSystem _fileSystem;
    private readonly IDiagnosticSink _diagnosticSink;

    /// <summary>Creates a document storage guard using the local filesystem and no-op diagnostic sink.</summary>
    public DocumentStorage(long maxFileSizeBytes = WorkbenchMetrics.DefaultMaxFileSizeBytes)
        : this(maxFileSizeBytes, LocalFileSystem.Default, NullDiagnosticSink.Instance)
    {
    }

    /// <summary>Creates a document storage guard with explicit filesystem and diagnostic collaborators.</summary>
    public DocumentStorage(long maxFileSizeBytes, IFileSystem fileSystem, IDiagnosticSink diagnosticSink)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxFileSizeBytes);
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentNullException.ThrowIfNull(diagnosticSink);
        _maxFileSizeBytes = maxFileSizeBytes;
        _fileSystem = fileSystem;
        _diagnosticSink = diagnosticSink;
    }

    /// <inheritdoc/>
    public long MaxFileSizeBytes => _maxFileSizeBytes;

    /// <inheritdoc/>
    public DocumentLoadResult Load(FileEntryId id)
    {
        try
        {
            if (!_fileSystem.FileExists(id.FullPath))
            {
                return new DocumentLoadResult.ReadFailed { Id = id, Reason = "File does not exist." };
            }

            long length = _fileSystem.GetFileLength(id.FullPath);
            if (length > _maxFileSizeBytes)
            {
                return new DocumentLoadResult.TooLarge
                {
                    Id = id,
                    ActualBytes = length,
                    MaxAllowedBytes = _maxFileSizeBytes,
                };
            }

            return new DocumentLoadResult.Loaded
            {
                Id = id,
                Content = _fileSystem.ReadAllText(id.FullPath),
                SizeBytes = length,
            };
        }
        catch (IOException ex)
        {
            _diagnosticSink.ReportWarning(nameof(DocumentStorage), $"Failed to read '{id.FullPath}': {ex.Message}", ex);
            return new DocumentLoadResult.ReadFailed { Id = id, Reason = ex.Message };
        }
        catch (UnauthorizedAccessException ex)
        {
            _diagnosticSink.ReportWarning(nameof(DocumentStorage), $"Access denied reading '{id.FullPath}': {ex.Message}", ex);
            return new DocumentLoadResult.ReadFailed { Id = id, Reason = ex.Message };
        }
    }

    /// <inheritdoc/>
    public DocumentSaveResult Save(FileEntryId id, string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        try
        {
            string? directory = Path.GetDirectoryName(id.FullPath);
            if (!string.IsNullOrEmpty(directory))
            {
                _fileSystem.CreateDirectory(directory);
            }

            _fileSystem.WriteAllText(id.FullPath, content, Utf8NoBom);
            return new DocumentSaveResult.Saved { Id = id };
        }
        catch (IOException ex)
        {
            _diagnosticSink.ReportWarning(nameof(DocumentStorage), $"Failed to save '{id.FullPath}': {ex.Message}", ex);
            return new DocumentSaveResult.Failed { Id = id, ErrorMessage = ex.Message };
        }
        catch (UnauthorizedAccessException ex)
        {
            _diagnosticSink.ReportWarning(nameof(DocumentStorage), $"Access denied saving '{id.FullPath}': {ex.Message}", ex);
            return new DocumentSaveResult.Failed { Id = id, ErrorMessage = ex.Message };
        }
    }
}
