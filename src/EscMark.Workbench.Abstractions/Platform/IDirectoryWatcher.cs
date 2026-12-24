namespace EscMark.Workbench.Abstractions.Platform;

/// <summary>
/// Active directory change subscription returned by <see cref="IDirectoryWatcherFactory"/>.
/// </summary>
public interface IDirectoryWatcher : IDisposable
{
    /// <summary>Canonical directory path currently being monitored.</summary>
    string DirectoryPath { get; }
}
