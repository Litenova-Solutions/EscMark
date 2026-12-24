using EscMark.Workbench.Abstractions.Platform;

namespace EscMark.Workbench.Platform;

/// <summary>
/// Wraps <see cref="FileSystemWatcher"/> behind <see cref="IDirectoryWatcher"/> and reports watcher errors to <see cref="IDiagnosticSink"/>.
/// </summary>
internal sealed class LocalDirectoryWatcher : IDirectoryWatcher
{
    private static readonly string GitSegment = $"{Path.DirectorySeparatorChar}.git{Path.DirectorySeparatorChar}";

    private readonly Action _onChanged;
    private readonly IDiagnosticSink _diagnosticSink;
    private FileSystemWatcher? _watcher;

    /// <summary>
    /// Creates an active directory watcher for <paramref name="directoryPath"/>.
    /// </summary>
    public LocalDirectoryWatcher(string directoryPath, Action onChanged, IDiagnosticSink diagnosticSink)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directoryPath);
        ArgumentNullException.ThrowIfNull(onChanged);
        ArgumentNullException.ThrowIfNull(diagnosticSink);

        DirectoryPath = Path.GetFullPath(directoryPath);
        _onChanged = onChanged;
        _diagnosticSink = diagnosticSink;

        FileSystemWatcher watcher = new(DirectoryPath)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.Size,
            EnableRaisingEvents = true,
        };
        watcher.Changed += OnWatcherEvent;
        watcher.Created += OnWatcherEvent;
        watcher.Deleted += OnWatcherEvent;
        watcher.Renamed += OnWatcherEvent;
        watcher.Error += OnWatcherError;
        _watcher = watcher;
    }

    private LocalDirectoryWatcher(string directoryPath, IDiagnosticSink diagnosticSink)
    {
        DirectoryPath = directoryPath;
        _onChanged = static () => { };
        _diagnosticSink = diagnosticSink;
    }

    /// <inheritdoc/>
    public string DirectoryPath { get; }

    /// <summary>Creates an inert watcher handle used when watching cannot be started.</summary>
    public static LocalDirectoryWatcher CreateInactive(string directoryPath, IDiagnosticSink diagnosticSink)
        => new(directoryPath, diagnosticSink);

    /// <inheritdoc/>
    public void Dispose()
    {
        FileSystemWatcher? watcher = Interlocked.Exchange(ref _watcher, null);
        if (watcher is null)
        {
            return;
        }

        watcher.Changed -= OnWatcherEvent;
        watcher.Created -= OnWatcherEvent;
        watcher.Deleted -= OnWatcherEvent;
        watcher.Renamed -= OnWatcherEvent;
        watcher.Error -= OnWatcherError;
        watcher.Dispose();
    }

    private void OnWatcherEvent(object sender, FileSystemEventArgs e)
    {
        if (e.FullPath.Contains(GitSegment, StringComparison.Ordinal))
        {
            return;
        }

        _onChanged();
    }

    private void OnWatcherError(object sender, ErrorEventArgs e)
    {
        Exception ex = e.GetException();
        _diagnosticSink.ReportWarning(nameof(LocalDirectoryWatcher), $"Directory watcher error for '{DirectoryPath}': {ex.Message}", ex);
    }
}
