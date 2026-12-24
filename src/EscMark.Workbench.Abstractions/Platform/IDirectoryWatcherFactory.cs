namespace EscMark.Workbench.Abstractions.Platform;

/// <summary>
/// Creates filesystem directory watchers without tying callers to concrete OS watcher types.
/// </summary>
public interface IDirectoryWatcherFactory
{
    /// <summary>Starts watching <paramref name="directoryPath"/> for file changes and invokes <paramref name="onChanged"/>.</summary>
    /// <param name="directoryPath">Root directory path to monitor recursively.</param>
    /// <param name="onChanged">Callback invoked when a change is observed.</param>
    /// <returns>A disposable watcher handle.</returns>
    IDirectoryWatcher Watch(string directoryPath, Action onChanged);
}
