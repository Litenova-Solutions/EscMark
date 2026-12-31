using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using EscMark.Workbench.Abstractions;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Platform;

namespace EscMark.Linux.Platform;

/// <summary>
/// Asynchronous native Linux file, folder, and save dialog host backed by <c>kdialog</c> or <c>zenity</c>.
/// </summary>
internal sealed class NativeFileDialogHost
{
    private enum DialogTool : byte
    {
        None = 0,
        KDialog = 1,
        Zenity = 2,
    }

    private static readonly Lazy<DialogTool> CachedTool = new(DetectDialogTool);

    private readonly ConcurrentQueue<InputEvent> _completedEvents = new();
    private readonly Action _wakeLoop;
    private readonly IDiagnosticSink? _diagnostics;

    /// <summary>Creates a native file dialog host that queues completed selections and wakes the UI event loop.</summary>
    /// <param name="wakeLoop">Thread-safe callback invoked when a dialog completes.</param>
    /// <param name="diagnostics">Optional diagnostic sink for missing tools or process failures.</param>
    public NativeFileDialogHost(Action wakeLoop, IDiagnosticSink? diagnostics = null)
    {
        ArgumentNullException.ThrowIfNull(wakeLoop);
        _wakeLoop = wakeLoop;
        _diagnostics = diagnostics;
    }

    /// <summary>Launches an asynchronous open-file dialog starting in <paramref name="initialDir"/>.</summary>
    /// <param name="initialDir">Optional starting directory.</param>
    public void RequestOpenFile(string? initialDir)
    {
        DialogTool tool = CachedTool.Value;
        if (tool == DialogTool.None)
        {
            ReportMissingTool("open file");
            return;
        }

        string dir = ResolveInitialDirectory(initialDir);
        StartDialog(
            tool,
            tool == DialogTool.KDialog
                ? ["--getopenfilename", dir, "Markdown Files (*.md *.markdown *.mdx)|All Files (*)"]
                : ["--file-selection", $"--filename={EnsureTrailingSeparator(dir)}", "--file-filter=Markdown | *.md *.markdown *.mdx", "--file-filter=All | *"],
            path => new InputEvent.ExternalFileOpened { FilePath = path },
            "open file");
    }

    /// <summary>Launches an asynchronous open-folder dialog starting in <paramref name="initialDir"/>.</summary>
    /// <param name="initialDir">Optional starting directory.</param>
    public void RequestOpenFolder(string? initialDir)
    {
        DialogTool tool = CachedTool.Value;
        if (tool == DialogTool.None)
        {
            ReportMissingTool("open folder");
            return;
        }

        string dir = ResolveInitialDirectory(initialDir);
        StartDialog(
            tool,
            tool == DialogTool.KDialog
                ? ["--getexistingdirectory", dir]
                : ["--file-selection", "--directory", $"--filename={EnsureTrailingSeparator(dir)}"],
            path => new InputEvent.ExternalFolderOpened { FolderPath = path },
            "open folder");
    }

    /// <summary>Launches an asynchronous save-file dialog starting in <paramref name="initialDir"/>.</summary>
    /// <param name="initialDir">Optional starting directory.</param>
    /// <param name="suggestedName">Suggested default filename.</param>
    /// <param name="exportFormat">Optional export format associated with the save action.</param>
    public void RequestSaveFile(string? initialDir, string suggestedName, ExportFormat? exportFormat)
    {
        DialogTool tool = CachedTool.Value;
        if (tool == DialogTool.None)
        {
            ReportMissingTool("save file");
            return;
        }

        string dir = ResolveInitialDirectory(initialDir);
        string safeName = string.IsNullOrWhiteSpace(suggestedName) ? "document.md" : suggestedName;
        string targetPath = Path.Combine(dir, safeName);

        string[] args = tool == DialogTool.KDialog
            ? ["--getsavefilename", targetPath, BuildKDialogSaveFilter(exportFormat)]
            : BuildZenitySaveArgs(targetPath, exportFormat);

        StartDialog(
            tool,
            args,
            path => new InputEvent.ExternalSavePathChosen
            {
                FilePath = path,
                ExportFormat = exportFormat,
            },
            "save file");
    }

    /// <summary>Dispatches all completed dialog events into <paramref name="workbench"/> on the UI thread.</summary>
    /// <param name="workbench">Target workbench session.</param>
    /// <returns><see langword="true"/> when at least one dialog event was dispatched.</returns>
    public bool DrainEvents(IWorkbench workbench)
    {
        ArgumentNullException.ThrowIfNull(workbench);

        bool drained = false;
        while (_completedEvents.TryDequeue(out InputEvent? ev))
        {
            workbench.Dispatch(ev);
            drained = true;
        }

        return drained;
    }

    private void StartDialog(
        DialogTool tool,
        string[] arguments,
        Func<string, InputEvent> eventFactory,
        string actionName)
    {
        string executable = tool == DialogTool.KDialog ? "kdialog" : "zenity";
        _ = Task.Run(() =>
        {
            try
            {
                var startInfo = new ProcessStartInfo(executable)
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                };
                for (int i = 0; i < arguments.Length; i++)
                {
                    startInfo.ArgumentList.Add(arguments[i]);
                }

                using Process? process = Process.Start(startInfo);
                if (process is null)
                {
                    _diagnostics?.ReportWarning(nameof(NativeFileDialogHost), $"Failed to start {executable} for {actionName} dialog.");
                    return;
                }

                string stdout = process.StandardOutput.ReadToEnd();
                string stderr = process.StandardError.ReadToEnd();
                process.WaitForExit();

                if (process.ExitCode == 0)
                {
                    string selectedPath = stdout.Trim();
                    if (!string.IsNullOrEmpty(selectedPath))
                    {
                        _completedEvents.Enqueue(eventFactory(selectedPath));
                        _wakeLoop();
                    }
                }
                else if (process.ExitCode != 1 && !string.IsNullOrWhiteSpace(stderr))
                {
                    _diagnostics?.ReportWarning(nameof(NativeFileDialogHost), $"{executable} exited with {process.ExitCode} for {actionName}: {stderr.Trim()}");
                }
            }
            catch (Win32Exception ex)
            {
                _diagnostics?.ReportWarning(nameof(NativeFileDialogHost), $"Could not launch {executable} for {actionName} dialog.", ex);
            }
            catch (InvalidOperationException ex)
            {
                _diagnostics?.ReportWarning(nameof(NativeFileDialogHost), $"Dialog process failed for {actionName}.", ex);
            }
        });
    }

    private void ReportMissingTool(string actionName)
    {
        _diagnostics?.ReportWarning(
            nameof(NativeFileDialogHost),
            $"Neither kdialog nor zenity was found on PATH; cannot show native {actionName} dialog.");
    }

    private static string ResolveInitialDirectory(string? initialDir)
    {
        if (!string.IsNullOrWhiteSpace(initialDir) && Directory.Exists(initialDir))
        {
            return initialDir;
        }

        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return !string.IsNullOrWhiteSpace(home) && Directory.Exists(home) ? home : "/";
    }

    private static string EnsureTrailingSeparator(string directory)
        => directory.EndsWith(Path.DirectorySeparatorChar) ? directory : directory + Path.DirectorySeparatorChar;

    private static string BuildKDialogSaveFilter(ExportFormat? exportFormat) => exportFormat switch
    {
        ExportFormat.Html => "HTML Files (*.html *.htm)|All Files (*)",
        ExportFormat.Pdf => "PDF Files (*.pdf)|All Files (*)",
        _ => "Markdown Files (*.md *.markdown *.mdx)|All Files (*)",
    };

    private static string[] BuildZenitySaveArgs(string targetPath, ExportFormat? exportFormat)
    {
        string filter = exportFormat switch
        {
            ExportFormat.Html => "--file-filter=HTML | *.html *.htm",
            ExportFormat.Pdf => "--file-filter=PDF | *.pdf",
            _ => "--file-filter=Markdown | *.md *.markdown *.mdx",
        };
        return ["--file-selection", "--save", "--confirm-overwrite", $"--filename={targetPath}", filter, "--file-filter=All | *"];
    }

    private static DialogTool DetectDialogTool()
    {
        string? desktop = Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP");
        bool isKde = !string.IsNullOrEmpty(desktop) && desktop.Contains("KDE", StringComparison.OrdinalIgnoreCase);

        bool hasKDialog = ExistsOnPath("kdialog");
        if (isKde && hasKDialog)
        {
            return DialogTool.KDialog;
        }

        if (hasKDialog)
        {
            return DialogTool.KDialog;
        }

        if (ExistsOnPath("zenity"))
        {
            return DialogTool.Zenity;
        }

        return DialogTool.None;
    }

    private static bool ExistsOnPath(string executableName)
    {
        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(pathEnv))
        {
            return false;
        }

        string[] dirs = pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        for (int i = 0; i < dirs.Length; i++)
        {
            try
            {
                string candidate = Path.Combine(dirs[i], executableName);
                if (File.Exists(candidate))
                {
                    return true;
                }
            }
            catch (ArgumentException)
            {
            }
        }

        return false;
    }
}
