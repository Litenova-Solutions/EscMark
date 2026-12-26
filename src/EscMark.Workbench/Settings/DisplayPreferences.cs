using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Settings;

/// <summary>
/// Cohesive entity owning active display, layout, and chrome preferences with validation against <see cref="WorkbenchMetrics"/>.
/// </summary>
internal sealed class DisplayPreferences
{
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
            useNativeWindowFrame: UseNativeWindowFrame);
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
}
