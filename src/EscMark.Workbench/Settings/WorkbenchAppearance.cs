using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Theming;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Theming;

namespace EscMark.Workbench.Settings;

/// <summary>
/// Domain aggregate root owning active theme, visual style, view mode, and persisted display preferences.
/// </summary>
internal sealed class WorkbenchAppearance : IAppearanceView
{
    private readonly WorkbenchSettings _baseSettings;
    private readonly DisplayPreferences _display;
    private readonly ThemePreference _theme;

    /// <summary>Initializes appearance state from persisted settings and theme preference.</summary>
    public WorkbenchAppearance(
        WorkbenchSettings baseSettings,
        DisplayPreferences display,
        ThemePreference theme)
    {
        ArgumentNullException.ThrowIfNull(baseSettings);
        ArgumentNullException.ThrowIfNull(display);
        ArgumentNullException.ThrowIfNull(theme);
        _baseSettings = baseSettings;
        _display = display;
        _theme = theme;
    }

    /// <summary>Underlying display preferences collaborator.</summary>
    public DisplayPreferences Display => _display;

    /// <summary>Underlying theme preference collaborator.</summary>
    public ThemePreference Theme => _theme;

    /// <inheritdoc />
    public ColorPalette Palette => _theme.Palette;

    /// <inheritdoc />
    public string ActiveThemeName => _theme.ActiveThemeName;

    /// <inheritdoc />
    public bool IsLightTheme => _theme.IsLightTheme;

    /// <inheritdoc />
    public UiStyle Style => _display.Style;

    /// <inheritdoc />
    public ViewMode ViewMode => _display.ViewMode;

    /// <inheritdoc />
    public bool ShowFileTree => _display.ShowFileTree;

    /// <inheritdoc />
    public bool ShowLineNumbers => _display.ShowLineNumbers;

    /// <inheritdoc />
    public bool EditorWordWrap => _display.WordWrapEditor;

    /// <inheritdoc />
    public bool ScrollEditorTables => _display.ScrollEditorTables;

    /// <inheritdoc />
    public bool SyncScroll => _display.SyncScrolling;

    /// <inheritdoc />
    public bool UseScaledHeadings => _display.ScaledHeadings && _display.Style != UiStyle.ClassicTui;

    /// <inheritdoc />
    public bool LoadRemoteImages => _display.LoadRemoteImages;

    /// <inheritdoc />
    public int PreviewWidthPercent => _display.PreviewWidthPercent;

    /// <inheritdoc />
    public bool UseNativeWindowFrame => _display.UseNativeWindowFrame;

    /// <inheritdoc />
    public bool FollowSystemTheme => _display.FollowSystemTheme;

    /// <inheritdoc />
    public bool ShowOutline => _display.ShowOutline;

    /// <summary>Most recently opened file paths ordered from most recent to oldest.</summary>
    public IReadOnlyList<string> RecentFiles => _display.RecentFiles;

    /// <summary>Most recently opened workspace folder paths ordered from most recent to oldest.</summary>
    public IReadOnlyList<string> RecentFolders => _display.RecentFolders;

    /// <summary>Whether the raw scaled-headings preference is enabled regardless of style.</summary>
    public bool ScaledHeadingsPreference => _display.ScaledHeadings;

    /// <summary>Whether the top menu bar is enabled.</summary>
    public bool ShowMenuBar => _display.ShowMenuBar;

    /// <summary>Sets the active UI surface style.</summary>
    public void SetStyle(UiStyle style) => _display.Style = style;

    /// <summary>Selects a built-in color theme palette.</summary>
    public ColorPalette SelectBuiltInTheme(BuiltInTheme theme) => _theme.SelectBuiltIn(theme);

    /// <summary>Toggles between dark and light themes.</summary>
    public ColorPalette ToggleDarkLight() => _theme.ToggleDarkLight();

    /// <summary>Cycles to the next built-in color theme.</summary>
    public ColorPalette CycleTheme() => _theme.CycleBuiltIn();

    /// <summary>Sets the active document view mode.</summary>
    public void SetViewMode(ViewMode mode) => _display.ViewMode = mode;

    /// <summary>Toggles visibility of the workspace file tree sidebar.</summary>
    public bool ToggleFileTree()
    {
        _display.ShowFileTree = !_display.ShowFileTree;
        return _display.ShowFileTree;
    }

    /// <summary>Toggles line number gutters in editor and preview panes.</summary>
    public bool ToggleLineNumbers()
    {
        _display.ShowLineNumbers = !_display.ShowLineNumbers;
        return _display.ShowLineNumbers;
    }

    /// <summary>Toggles soft word wrapping in the raw Markdown editor.</summary>
    public bool ToggleWordWrap()
    {
        _display.WordWrapEditor = !_display.WordWrapEditor;
        return _display.WordWrapEditor;
    }

    /// <summary>Toggles horizontally scrollable non-wrapping table blocks in the raw Markdown editor.</summary>
    public bool ToggleScrollEditorTables()
    {
        _display.ScrollEditorTables = !_display.ScrollEditorTables;
        return _display.ScrollEditorTables;
    }

    /// <summary>Toggles synchronized scrolling in split views.</summary>
    public bool ToggleSyncScroll()
    {
        _display.SyncScrolling = !_display.SyncScrolling;
        return _display.SyncScrolling;
    }

    /// <summary>Toggles scaled H1-H3 headings in the preview pane.</summary>
    public bool ToggleScaledHeadings()
    {
        _display.ScaledHeadings = !_display.ScaledHeadings;
        return _display.ScaledHeadings;
    }

    /// <summary>Toggles asynchronous remote HTTP/HTTPS image loading in the preview pane.</summary>
    public bool ToggleLoadRemoteImages()
    {
        _display.LoadRemoteImages = !_display.LoadRemoteImages;
        return _display.LoadRemoteImages;
    }

    /// <summary>Sets the centered Preview reading column width percentage.</summary>
    public void SetPreviewWidthPercent(int percent) => _display.SetPreviewWidthPercent(percent);

    /// <summary>Toggles the top menu bar when native window decorations are enabled.</summary>
    public bool ToggleMenuBar() => _display.ToggleMenuBar();

    /// <summary>Toggles the OS native window frame preference.</summary>
    public bool ToggleNativeWindowFrame()
    {
        _display.UseNativeWindowFrame = !_display.UseNativeWindowFrame;
        if (!_display.UseNativeWindowFrame)
        {
            _display.ShowMenuBar = true;
        }

        return _display.UseNativeWindowFrame;
    }

    /// <summary>Toggles automatic system light/dark theme following.</summary>
    public bool ToggleFollowSystemTheme()
    {
        _display.FollowSystemTheme = !_display.FollowSystemTheme;
        return _display.FollowSystemTheme;
    }

    /// <summary>Sets whether the active theme follows the OS light/dark preference.</summary>
    public void SetFollowSystemTheme(bool follow) => _display.FollowSystemTheme = follow;

    /// <summary>Toggles visibility of the heading outline panel in the sidebar.</summary>
    public bool ToggleShowOutline()
    {
        _display.ShowOutline = !_display.ShowOutline;
        return _display.ShowOutline;
    }

    /// <summary>Records a recently opened file path.</summary>
    public void RecordRecentFile(string path) => _display.RecordRecentFile(path);

    /// <summary>Records a recently opened workspace folder path.</summary>
    public void RecordRecentFolder(string path) => _display.RecordRecentFolder(path);

    /// <inheritdoc />
    public WorkbenchSettings CaptureSettings(int windowWidth, int windowHeight, int fontSizePoints)
        => _display.ApplyTo(_baseSettings).With(
            fontSizePoints: WorkbenchMetrics.ClampFontSizePoints(fontSizePoints),
            windowWidth: Math.Max(480, windowWidth),
            windowHeight: Math.Max(320, windowHeight),
            theme: _theme.ActiveThemeName,
            lastDarkTheme: _theme.LastDarkThemeName,
            lastLightTheme: _theme.LastLightThemeName);
}
