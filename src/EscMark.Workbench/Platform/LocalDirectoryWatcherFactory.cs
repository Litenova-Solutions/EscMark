using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Diagnostics;

namespace EscMark.Workbench.Platform;

/// <summary>
/// Creates <see cref="LocalDirectoryWatcher"/> instances while routing startup errors to <see cref="IDiagnosticSink"/>.
/// </summary>
internal sealed class LocalDirectoryWatcherFactory : IDirectoryWatcherFactory
{
    private readonly IFileSystem _fileSystem;
    private readonly IDiagnosticSink _diagnosticSink;

    /// <summary>Creates a watcher factory backed by the local filesystem and no-op diagnostic sink.</summary>
    public LocalDirectoryWatcherFactory()
        : this(LocalFileSystem.Default, NullDiagnosticSink.Instance)
    {
    }

    /// <summary>Creates a watcher factory with explicit filesystem and diagnostic sink collaborators.</summary>
    public LocalDirectoryWatcherFactory(IFileSystem fileSystem, IDiagnosticSink diagnosticSink)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentNullException.ThrowIfNull(diagnosticSink);
        _fileSystem = fileSystem;
        _diagnosticSink = diagnosticSink;
    }

    private static readonly string[] UnsafeRoots =
    [
        "/",
        "/home",
        "/usr",
        "/var",
        "/etc",
        "/proc",
        "/sys",
        "/tmp",
    ];

    /// <inheritdoc/>
    public IDirectoryWatcher Watch(string directoryPath, Action onChanged)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directoryPath);
        ArgumentNullException.ThrowIfNull(onChanged);

        string fullPath = Path.GetFullPath(directoryPath);
        if (!_fileSystem.DirectoryExists(fullPath))
        {
            return LocalDirectoryWatcher.CreateInactive(fullPath, _diagnosticSink);
        }

        if (IsUnsafeWatchRoot(fullPath))
        {
            _diagnosticSink.ReportWarning(
                nameof(LocalDirectoryWatcherFactory),
                $"Skipping recursive directory watch on broad system or home root '{fullPath}'.");
            return LocalDirectoryWatcher.CreateInactive(fullPath, _diagnosticSink);
        }

        try
        {
            return new LocalDirectoryWatcher(fullPath, onChanged, _diagnosticSink);
        }
        catch (IOException ex)
        {
            _diagnosticSink.ReportWarning(
                nameof(LocalDirectoryWatcherFactory),
                $"Unable to watch directory '{fullPath}': {ex.Message}",
                ex);
            return LocalDirectoryWatcher.CreateInactive(fullPath, _diagnosticSink);
        }
        catch (UnauthorizedAccessException ex)
        {
            _diagnosticSink.ReportWarning(
                nameof(LocalDirectoryWatcherFactory),
                $"Access denied while watching directory '{fullPath}': {ex.Message}",
                ex);
            return LocalDirectoryWatcher.CreateInactive(fullPath, _diagnosticSink);
        }
    }

    private static bool IsUnsafeWatchRoot(string fullPath)
    {
        string normalized = TrimTrailingSeparators(fullPath);
        string userProfile = TrimTrailingSeparators(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        if (!string.IsNullOrEmpty(userProfile) && string.Equals(normalized, userProfile, StringComparison.Ordinal))
        {
            return true;
        }

        for (int i = 0; i < UnsafeRoots.Length; i++)
        {
            if (string.Equals(normalized, UnsafeRoots[i], StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static string TrimTrailingSeparators(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return string.Empty;
        }

        string trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return trimmed.Length == 0 ? Path.DirectorySeparatorChar.ToString() : trimmed;
    }
}
