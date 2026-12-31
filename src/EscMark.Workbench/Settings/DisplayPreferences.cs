using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Settings;

/// <summary>
/// Cohesive entity owning active display, layout, and chrome preferences with validation against <see cref="WorkbenchMetrics"/>.
/// </summary>
internal sealed class DisplayPreferences
{
    /// <summary>Maximum number of persisted recent file paths.</summary>
    public const int MaxRecentFiles = 15;

    /// <summary>Maximum number of persisted recent workspace folder paths.</summary>
    public const int MaxRecentFolders = 10;

    /// <summary>Initializes display preferences from a persisted <see cref="WorkbenchSettings"/> snapshot.</summary>
    public DisplayPreferences(WorkbenchSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Style = settings.Style;
        ViewMode = settings.ViewMode;
        ShowFileTree = settings.ShowFileTree;
        ShowLineNumbers = settings.ShowLineNumbers;
        WordWrapEditor = settings.WordWrapEditor;
        ScrollEditorTables = settings.ScrollEditorTables;
        SyncScrolling = settings.SyncScrolling;
        ScaledHeadings = settings.ScaledHeadings;
        LoadRemoteImages = settings.LoadRemoteImages;
        PreviewWidthPercent = NormalizePreviewWidthPercent(settings.PreviewWidthPercent);
        UseNativeWindowFrame = settings.UseNativeWindowFrame;
        ShowMenuBar = !settings.UseNativeWindowFrame || settings.ShowMenuBar;
        FollowSystemTheme = settings.FollowSystemTheme;
        ShowOutline = settings.ShowOutline;
        RecentFiles = CopyDistinctPaths(settings.RecentFiles, MaxRecentFiles);
        RecentFolders = CopyDistinctPaths(settings.RecentFolders, MaxRecentFolders);
    }

    /// <summary>Selected UI surface style.</summary>
    public UiStyle Style { get; set; }

    /// <summary>Active document view mode.</summary>
    public ViewMode ViewMode { get; set; }

    /// <summary>Whether the workspace file tree panel is visible.</summary>
    public bool ShowFileTree { get; set; }

    /// <summary>Whether line numbers are shown in both editor and preview panes.</summary>
    public bool ShowLineNumbers { get; set; }

    /// <summary>Whether soft word wrapping is active in the editor.</summary>
    public bool WordWrapEditor { get; set; }

    /// <summary>Whether wide Markdown tables in Editor mode render as horizontally scrollable non-wrapping blocks.</summary>
    public bool ScrollEditorTables { get; set; }

    /// <summary>Whether scrolling stays synchronized in split views.</summary>
    public bool SyncScrolling { get; set; }

    /// <summary>Whether scaled headings are enabled in the preview pane.</summary>
    public bool ScaledHeadings { get; set; }

    /// <summary>Whether remote HTTP/HTTPS images are loaded asynchronously in the preview pane.</summary>
    public bool LoadRemoteImages { get; set; }

    /// <summary>Centered Preview reading column percentage validated against <see cref="WorkbenchMetrics.PreviewWidthPresets"/>.</summary>
    public int PreviewWidthPercent { get; private set; }

    /// <summary>Whether the top menu bar is visible (always true when integrated titlebar is active).</summary>
    public bool ShowMenuBar { get; set; }

    /// <summary>Whether native OS window decorations are used.</summary>
    public bool UseNativeWindowFrame { get; set; }

    /// <summary>Whether the active theme automatically follows the operating system light or dark preference.</summary>
    public bool FollowSystemTheme { get; set; }

    /// <summary>Whether the heading outline panel is shown in the sidebar.</summary>
    public bool ShowOutline { get; set; }

    /// <summary>Most recently opened file paths ordered from most recent to oldest.</summary>
    public List<string> RecentFiles { get; }

    /// <summary>Most recently opened workspace folder paths ordered from most recent to oldest.</summary>
    public List<string> RecentFolders { get; }

    /// <summary>Records <paramref name="path"/> at the front of <see cref="RecentFiles"/>, capped at <see cref="MaxRecentFiles"/>.</summary>
    public void RecordRecentFile(string path) => RecordRecentPath(RecentFiles, path, MaxRecentFiles);

    /// <summary>Records <paramref name="path"/> at the front of <see cref="RecentFolders"/>, capped at <see cref="MaxRecentFolders"/>.</summary>
    public void RecordRecentFolder(string path) => RecordRecentPath(RecentFolders, path, MaxRecentFolders);

    /// <summary>Sets the preview reading column width percentage if supported; otherwise defaults to 100.</summary>
    public void SetPreviewWidthPercent(int percent)
        => PreviewWidthPercent = NormalizePreviewWidthPercent(percent);

    /// <summary>Toggles the top menu bar when native OS window decorations are enabled.</summary>
    public bool ToggleMenuBar()
    {
        if (!UseNativeWindowFrame)
        {
            ShowMenuBar = true;
            return false;
        }

        ShowMenuBar = !ShowMenuBar;
        return true;
    }

    /// <summary>Copies these preferences into a <see cref="WorkbenchSettings"/> snapshot.</summary>
    public WorkbenchSettings ApplyTo(WorkbenchSettings baseSettings)
    {
        ArgumentNullException.ThrowIfNull(baseSettings);
        return baseSettings.With(
            style: Style,
            viewMode: ViewMode,
            showFileTree: ShowFileTree,
            showLineNumbers: ShowLineNumbers,
            wordWrapEditor: WordWrapEditor,
            scrollEditorTables: ScrollEditorTables,
            syncScrolling: SyncScrolling,
            scaledHeadings: ScaledHeadings,
            loadRemoteImages: LoadRemoteImages,
            previewWidthPercent: PreviewWidthPercent,
            showMenuBar: ShowMenuBar,
            useNativeWindowFrame: UseNativeWindowFrame,
            recentFiles: [.. RecentFiles],
            recentFolders: [.. RecentFolders],
            followSystemTheme: FollowSystemTheme,
            showOutline: ShowOutline);
    }

    /// <summary>Normalizes a preview width percentage against <see cref="WorkbenchMetrics.PreviewWidthPresets"/>.</summary>
    public static int NormalizePreviewWidthPercent(int percent)
    {
        IReadOnlyList<int> presets = WorkbenchMetrics.PreviewWidthPresets;
        for (int i = 0; i < presets.Count; i++)
        {
            if (presets[i] == percent)
            {
                return percent;
            }
        }

        return 100;
    }

    private static List<string> CopyDistinctPaths(IReadOnlyList<string>? paths, int maxCount)
    {
        List<string> result = [];
        if (paths is null)
        {
            return result;
        }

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

    private static void RecordRecentPath(List<string> list, string path, int maxCount)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        string normalized = Path.GetFullPath(path.Trim());
        for (int i = list.Count - 1; i >= 0; i--)
        {
            if (string.Equals(list[i], normalized, StringComparison.Ordinal))
            {
                list.RemoveAt(i);
            }
        }

        list.Insert(0, normalized);
        while (list.Count > maxCount)
        {
            list.RemoveAt(list.Count - 1);
        }
    }
}
