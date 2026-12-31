using System.Text.Json;
using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Diagnostics;
using EscMark.Workbench.Layout;
using EscMark.Workbench.Platform;

namespace EscMark.Workbench.Settings;

/// <summary>
/// File-backed <see cref="ISettingsStore"/> using AOT-safe source-generated JSON serialization.
/// </summary>
internal sealed class FileSettingsStore : ISettingsStore
{
    private readonly IFileSystem _fileSystem;
    private readonly IEnvironment _environment;
    private readonly IUiStyleParser _styleParser;
    private readonly IViewModeParser _viewModeParser;
    private readonly IDiagnosticSink _diagnosticSink;

    /// <summary>Creates a settings store using local platform collaborators and a no-op diagnostic sink.</summary>
    public FileSettingsStore()
        : this(LocalFileSystem.Default, LocalEnvironment.Default, new UiStyleParser(), new ViewModeParser(), NullDiagnosticSink.Instance)
    {
    }

    /// <summary>Creates a settings store with explicit platform, parser, and diagnostic collaborators.</summary>
    public FileSettingsStore(
        IFileSystem fileSystem,
        IEnvironment environment,
        IUiStyleParser styleParser,
        IViewModeParser viewModeParser,
        IDiagnosticSink diagnosticSink)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(styleParser);
        ArgumentNullException.ThrowIfNull(viewModeParser);
        ArgumentNullException.ThrowIfNull(diagnosticSink);
        _fileSystem = fileSystem;
        _environment = environment;
        _styleParser = styleParser;
        _viewModeParser = viewModeParser;
        _diagnosticSink = diagnosticSink;
    }

    /// <inheritdoc/>
    public string SettingsFilePath
    {
        get
        {
            string configRoot = _environment.GetEnvironmentVariable("XDG_CONFIG_HOME")
                ?? Path.Combine(_environment.GetUserProfileDirectory(), ".config");
            return Path.Combine(configRoot, "escmark", "settings.json");
        }
    }

    /// <inheritdoc/>
    public WorkbenchSettings Load()
    {
        string path = SettingsFilePath;
        if (!_fileSystem.FileExists(path))
        {
            return WorkbenchSettings.Default;
        }

        try
        {
            string json = _fileSystem.ReadAllText(path);
            WorkbenchSettings? parsed = JsonSerializer.Deserialize(json, SettingsJsonContext.Default.WorkbenchSettings);
            return Sanitize(parsed ?? WorkbenchSettings.Default);
        }
        catch (IOException ex)
        {
            _diagnosticSink.ReportWarning(nameof(FileSettingsStore), $"Failed to read settings file '{path}': {ex.Message}", ex);
            return WorkbenchSettings.Default;
        }
        catch (JsonException ex)
        {
            _diagnosticSink.ReportWarning(nameof(FileSettingsStore), $"Failed to parse settings file '{path}': {ex.Message}", ex);
            return WorkbenchSettings.Default;
        }
    }

    /// <inheritdoc/>
    public void Save(WorkbenchSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        string path = SettingsFilePath;

        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                _fileSystem.CreateDirectory(dir);
            }

            string json = JsonSerializer.Serialize(Sanitize(settings), SettingsJsonContext.Default.WorkbenchSettings);
            string tempPath = $"{path}.tmp";
            _fileSystem.WriteAllText(tempPath, json);
            _fileSystem.MoveFile(tempPath, path, overwrite: true);
        }
        catch (IOException ex)
        {
            _diagnosticSink.ReportWarning(nameof(FileSettingsStore), $"Failed to write settings file '{path}': {ex.Message}", ex);
        }
        catch (UnauthorizedAccessException ex)
        {
            _diagnosticSink.ReportWarning(nameof(FileSettingsStore), $"Access denied writing settings file '{path}': {ex.Message}", ex);
        }
    }

    private WorkbenchSettings Sanitize(WorkbenchSettings settings)
    {
        _ = _styleParser;
        _ = _viewModeParser;
        return new WorkbenchSettings
        {
            Style = settings.Style,
            Theme = string.IsNullOrWhiteSpace(settings.Theme) ? WorkbenchSettings.Default.Theme : settings.Theme,
            LastDarkTheme = string.IsNullOrWhiteSpace(settings.LastDarkTheme) ? WorkbenchSettings.Default.LastDarkTheme : settings.LastDarkTheme,
            LastLightTheme = string.IsNullOrWhiteSpace(settings.LastLightTheme) ? WorkbenchSettings.Default.LastLightTheme : settings.LastLightTheme,
            ViewMode = settings.ViewMode,
            ShowFileTree = settings.ShowFileTree,
            ShowLineNumbers = settings.ShowLineNumbers,
            WordWrapEditor = settings.WordWrapEditor,
            ScrollEditorTables = settings.ScrollEditorTables,
            SyncScrolling = settings.SyncScrolling,
            ScaledHeadings = settings.ScaledHeadings,
            LoadRemoteImages = settings.LoadRemoteImages,
            PreviewWidthPercent = DisplayPreferences.NormalizePreviewWidthPercent(settings.PreviewWidthPercent),
            ShowMenuBar = settings.ShowMenuBar,
            UseNativeWindowFrame = settings.UseNativeWindowFrame,
            FontSizePoints = WorkbenchMetrics.ClampFontSizePoints(settings.FontSizePoints),
            WindowWidth = Math.Clamp(settings.WindowWidth, 480, 7680),
            WindowHeight = Math.Clamp(settings.WindowHeight, 320, 4320),
            TreeWidthRatio = WorkbenchMetrics.ClampTreeWidthRatio(settings.TreeWidthRatio),
            SplitRatio = WorkbenchMetrics.ClampSplitRatio(settings.SplitRatio),
            RecentFiles = SanitizePathList(settings.RecentFiles, DisplayPreferences.MaxRecentFiles),
            RecentFolders = SanitizePathList(settings.RecentFolders, DisplayPreferences.MaxRecentFolders),
            FollowSystemTheme = settings.FollowSystemTheme,
            ShowOutline = settings.ShowOutline,
        };
    }

    private static List<string> SanitizePathList(IReadOnlyList<string>? paths, int maxCount)
    {
        if (paths is null || paths.Count == 0)
        {
            return [];
        }

        List<string> result = [];
        HashSet<string> seen = new(StringComparer.Ordinal);
        for (int i = 0; i < paths.Count && result.Count < maxCount; i++)
        {
            string? raw = paths[i];
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            string trimmed = raw.Trim();
            if (seen.Add(trimmed))
            {
                result.Add(trimmed);
            }
        }

        return result;
    }
}
