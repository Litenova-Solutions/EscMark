using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Settings;

namespace EscMark.Workbench.Abstractions.Settings;

/// <summary>
/// Persisted user preferences and last window/layout state saved to <c>~/.config/escmark/settings.json</c>.
/// </summary>
public sealed class WorkbenchSettings
{
    /// <summary>Selected UI style (<see cref="UiStyle.Flat"/>, <see cref="UiStyle.ClassicTui"/>, <see cref="UiStyle.Islands"/>, or <see cref="UiStyle.Shadcn"/>).</summary>
    public UiStyle Style { get; init; } = UiStyle.Flat;

    /// <summary>Active theme name or scheme file path.</summary>
    public string Theme { get; init; } = "Rider Dark";

    /// <summary>Most recently used dark theme restored by the Dark/Light toggle.</summary>
    public string LastDarkTheme { get; init; } = "Rider Dark";

    /// <summary>Most recently used light theme restored by the Dark/Light toggle.</summary>
    public string LastLightTheme { get; init; } = "Rider Light";

    /// <summary>Last active document view mode.</summary>
    public ViewMode ViewMode { get; init; } = ViewMode.SplitHorizontal;

    /// <summary>Whether the workspace file tree panel is open by default.</summary>
    public bool ShowFileTree { get; init; } = true;

    /// <summary>Whether line numbers are shown in both editor and preview panes.</summary>
    public bool ShowLineNumbers { get; init; } = true;

    /// <summary>Whether soft word wrapping is enabled in the raw markdown editor.</summary>
    public bool WordWrapEditor { get; init; } = true;

    /// <summary>Whether wide Markdown tables in Editor mode render as horizontally scrollable non-wrapping blocks.</summary>
    public bool ScrollEditorTables { get; init; } = true;

    /// <summary>Whether scrolling in Split view stays synchronized between Editor and Preview.</summary>
    public bool SyncScrolling { get; init; } = true;

    /// <summary>Whether Preview renders GitHub-style scaled headings (larger H1-H3 with H1/H2 bottom dividers).</summary>
    public bool ScaledHeadings { get; init; } = true;

    /// <summary>Whether remote HTTP/HTTPS images are fetched asynchronously and rendered in Preview.</summary>
    public bool LoadRemoteImages { get; init; } = true;

    /// <summary>Centered content column width percentage used when Preview spans the full window (50, 65, 80, or 100).</summary>
    public int PreviewWidthPercent { get; init; } = 100;

    /// <summary>Whether the top menu bar is shown (always shown when integrated titlebar is active).</summary>
    public bool ShowMenuBar { get; init; } = true;

    /// <summary>Whether to use the operating system's native window titlebar instead of the integrated top strip.</summary>
    public bool UseNativeWindowFrame { get; init; }

    /// <summary>Last used base font size in points.</summary>
    public int FontSizePoints { get; init; } = WorkbenchMetrics.DefaultFontSizePoints;

    /// <summary>Last saved logical window width in pixels.</summary>
    public int WindowWidth { get; init; } = WorkbenchMetrics.DefaultWindowWidth;

    /// <summary>Last saved logical window height in pixels.</summary>
    public int WindowHeight { get; init; } = WorkbenchMetrics.DefaultWindowHeight;

    /// <summary>Last saved file tree width ratio.</summary>
    public float TreeWidthRatio { get; init; } = WorkbenchMetrics.DefaultTreeWidthRatio;

    /// <summary>Last saved editor/preview split ratio.</summary>
    public float SplitRatio { get; init; } = WorkbenchMetrics.DefaultSplitRatio;

    /// <summary>Most recently opened file paths persisted for the Start Page and File menu.</summary>
    public IReadOnlyList<string> RecentFiles { get; init; } = [];

    /// <summary>Most recently opened workspace folder paths persisted for the Start Page and File menu.</summary>
    public IReadOnlyList<string> RecentFolders { get; init; } = [];

    /// <summary>Whether the active theme automatically follows the operating system light or dark preference.</summary>
    public bool FollowSystemTheme { get; init; }

    /// <summary>Whether the heading outline panel is shown in the sidebar.</summary>
    public bool ShowOutline { get; init; }

    /// <summary>Default initial settings.</summary>
    public static WorkbenchSettings Default { get; } = new();

    /// <summary>
    /// Returns a copy of this settings snapshot with only the supplied properties replaced.
    /// </summary>
    public WorkbenchSettings With(
        UiStyle? style = null,
        string? theme = null,
        string? lastDarkTheme = null,
        string? lastLightTheme = null,
        ViewMode? viewMode = null,
        bool? showFileTree = null,
        bool? showLineNumbers = null,
        bool? wordWrapEditor = null,
        bool? scrollEditorTables = null,
        bool? syncScrolling = null,
        bool? scaledHeadings = null,
        bool? loadRemoteImages = null,
        int? previewWidthPercent = null,
        bool? showMenuBar = null,
        bool? useNativeWindowFrame = null,
        int? fontSizePoints = null,
        int? windowWidth = null,
        int? windowHeight = null,
        float? treeWidthRatio = null,
        float? splitRatio = null,
        IReadOnlyList<string>? recentFiles = null,
        IReadOnlyList<string>? recentFolders = null,
        bool? followSystemTheme = null,
        bool? showOutline = null)
        => new()
        {
            Style = style ?? Style,
            Theme = theme ?? Theme,
            LastDarkTheme = lastDarkTheme ?? LastDarkTheme,
            LastLightTheme = lastLightTheme ?? LastLightTheme,
            ViewMode = viewMode ?? ViewMode,
            ShowFileTree = showFileTree ?? ShowFileTree,
            ShowLineNumbers = showLineNumbers ?? ShowLineNumbers,
            WordWrapEditor = wordWrapEditor ?? WordWrapEditor,
            ScrollEditorTables = scrollEditorTables ?? ScrollEditorTables,
            SyncScrolling = syncScrolling ?? SyncScrolling,
            ScaledHeadings = scaledHeadings ?? ScaledHeadings,
            LoadRemoteImages = loadRemoteImages ?? LoadRemoteImages,
            PreviewWidthPercent = previewWidthPercent ?? PreviewWidthPercent,
            ShowMenuBar = showMenuBar ?? ShowMenuBar,
            UseNativeWindowFrame = useNativeWindowFrame ?? UseNativeWindowFrame,
            FontSizePoints = fontSizePoints ?? FontSizePoints,
            WindowWidth = windowWidth ?? WindowWidth,
            WindowHeight = windowHeight ?? WindowHeight,
            TreeWidthRatio = treeWidthRatio ?? TreeWidthRatio,
            SplitRatio = splitRatio ?? SplitRatio,
            RecentFiles = recentFiles ?? RecentFiles,
            RecentFolders = recentFolders ?? RecentFolders,
            FollowSystemTheme = followSystemTheme ?? FollowSystemTheme,
            ShowOutline = showOutline ?? ShowOutline,
        };
}
