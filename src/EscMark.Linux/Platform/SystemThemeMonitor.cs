using System.ComponentModel;
using System.Diagnostics;
using EscMark.Workbench.Abstractions.Platform;

namespace EscMark.Linux.Platform;

/// <summary>
/// Monitors the desktop color-scheme preference via the XDG Desktop Portal (<c>org.freedesktop.appearance.color-scheme</c>).
/// </summary>
internal sealed class SystemThemeMonitor : IDisposable
{
    private static readonly TimeSpan InitialDelay = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);

    private readonly Action<bool> _onThemeChanged;
    private readonly Action _wakeLoop;
    private readonly IDiagnosticSink? _diagnostics;
    private readonly Timer _timer;

    private int _polling;
    private bool? _lastIsDark;
    private bool _disposed;

    /// <summary>Creates and starts a background portal theme monitor.</summary>
    /// <param name="onThemeChanged">Callback invoked when the OS preference changes (<see langword="true"/> for dark, <see langword="false"/> for light).</param>
    /// <param name="wakeLoop">Thread-safe callback invoked after <paramref name="onThemeChanged"/> to wake the event loop.</param>
    /// <param name="diagnostics">Optional diagnostic sink for portal invocation failures.</param>
    public SystemThemeMonitor(Action<bool> onThemeChanged, Action wakeLoop, IDiagnosticSink? diagnostics = null)
    {
        ArgumentNullException.ThrowIfNull(onThemeChanged);
        ArgumentNullException.ThrowIfNull(wakeLoop);

        _onThemeChanged = onThemeChanged;
        _wakeLoop = wakeLoop;
        _diagnostics = diagnostics;
        _timer = new Timer(OnTimerTick, state: null, InitialDelay, PollInterval);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _timer.Dispose();
    }

    private void OnTimerTick(object? state)
    {
        if (_disposed || Interlocked.CompareExchange(ref _polling, 1, 0) != 0)
        {
            return;
        }

        try
        {
            bool? isDark = QueryColorScheme();
            if (_disposed || !isDark.HasValue || _lastIsDark == isDark)
            {
                return;
            }

            _lastIsDark = isDark;
            _onThemeChanged(isDark.Value);
            _wakeLoop();
        }
        finally
        {
            Interlocked.Exchange(ref _polling, 0);
        }
    }

    private bool? QueryColorScheme()
    {
        try
        {
            var startInfo = new ProcessStartInfo("gdbus")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            startInfo.ArgumentList.Add("call");
            startInfo.ArgumentList.Add("--session");
            startInfo.ArgumentList.Add("--dest");
            startInfo.ArgumentList.Add("org.freedesktop.portal.Desktop");
            startInfo.ArgumentList.Add("--object-path");
            startInfo.ArgumentList.Add("/org/freedesktop/portal/desktop");
            startInfo.ArgumentList.Add("--method");
            startInfo.ArgumentList.Add("org.freedesktop.portal.Settings.Read");
            startInfo.ArgumentList.Add("org.freedesktop.appearance");
            startInfo.ArgumentList.Add("color-scheme");

            using Process? process = Process.Start(startInfo);
            if (process is null)
            {
                return null;
            }

            string output = process.StandardOutput.ReadToEnd();
            if (!process.WaitForExit(1500))
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException)
                {
                }

                return null;
            }

            if (process.ExitCode != 0)
            {
                return null;
            }

            return ParsePortalResponse(output);
        }
        catch (Win32Exception)
        {
            return null;
        }
        catch (InvalidOperationException ex)
        {
            _diagnostics?.ReportWarning(nameof(SystemThemeMonitor), "Failed to query XDG portal color-scheme.", ex);
            return null;
        }
    }

    private static bool? ParsePortalResponse(string output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return null;
        }

        if (output.Contains("uint32 1", StringComparison.Ordinal))
        {
            return true;
        }

        if (output.Contains("uint32 2", StringComparison.Ordinal))
        {
            return false;
        }

        return null;
    }
}
