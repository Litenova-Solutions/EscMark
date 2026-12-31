using System.Globalization;
using EscMark.Workbench.Abstractions.Platform;

namespace EscMark.Linux.Diagnostics;

/// <summary>
/// Thread-safe file-backed <see cref="IDiagnosticSink"/> that writes bounded rotating logs under XDG state storage.
/// </summary>
internal sealed class FileDiagnosticSink : IDiagnosticSink
{
    private const long MaxLogFileBytes = 512L * 1024;

    private readonly string _logFilePath;
    private readonly Lock _writeLock = new();

    /// <summary>Creates a file diagnostic sink writing to <paramref name="logFilePath"/> or the default XDG state log path.</summary>
    /// <param name="logFilePath">Explicit log file path, or <see langword="null"/> to use <c>$XDG_STATE_HOME/escmark/escmark.log</c>.</param>
    public FileDiagnosticSink(string? logFilePath = null)
    {
        _logFilePath = string.IsNullOrWhiteSpace(logFilePath) ? ResolveDefaultLogPath() : logFilePath;
    }

    /// <summary>Absolute path of the active diagnostic log file.</summary>
    public string LogFilePath => _logFilePath;

    /// <inheritdoc />
    public void ReportWarning(string source, string message, Exception? exception = null)
        => WriteEntry("WARN", source, message, exception);

    /// <inheritdoc />
    public void ReportError(string source, string message, Exception? exception = null)
        => WriteEntry("ERR", source, message, exception);

    private void WriteEntry(string level, string source, string message, Exception? exception)
    {
        string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
        string safeSource = string.IsNullOrWhiteSpace(source) ? "EscMark" : source;
        string safeMessage = message ?? string.Empty;
        string line = exception is null
            ? $"[{timestamp}] [{level}] [{safeSource}] {safeMessage}{Environment.NewLine}"
            : $"[{timestamp}] [{level}] [{safeSource}] {safeMessage}: {exception.GetType().Name}: {exception.Message}{Environment.NewLine}";

        lock (_writeLock)
        {
            try
            {
                string? directory = Path.GetDirectoryName(_logFilePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                RotateIfNeeded();
                File.AppendAllText(_logFilePath, line);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    private void RotateIfNeeded()
    {
        var info = new FileInfo(_logFilePath);
        if (!info.Exists || info.Length < MaxLogFileBytes)
        {
            return;
        }

        string backupPath = $"{_logFilePath}.1";
        File.Move(_logFilePath, backupPath, overwrite: true);
    }

    private static string ResolveDefaultLogPath()
    {
        string? xdgState = Environment.GetEnvironmentVariable("XDG_STATE_HOME");
        string stateRoot = string.IsNullOrWhiteSpace(xdgState)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "state")
            : xdgState;
        return Path.Combine(stateRoot, "escmark", "escmark.log");
    }
}
