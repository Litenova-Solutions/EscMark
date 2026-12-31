using EscMark.Workbench.Abstractions.Theming;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Abstractions.Settings;

/// <summary>
/// Read-only view of the active theme, visual style, view mode, and user appearance preferences.
/// </summary>
public interface IAppearanceView
{
    /// <summary>Resolved active color palette.</summary>
    ColorPalette Palette { get; }

    /// <summary>Name of the currently active theme.</summary>
    string ActiveThemeName { get; }

    /// <summary>Whether the active theme uses a light background palette.</summary>
    bool IsLightTheme { get; }

    /// <summary>Active visual surface style.</summary>
    UiStyle Style { get; }

    /// <summary>Active document view mode.</summary>
    ViewMode ViewMode { get; }

    /// <summary>Whether the workspace file tree sidebar is visible.</summary>
    bool ShowFileTree { get; }

    /// <summary>Whether line numbers are displayed in the editor and preview panes.</summary>
    bool ShowLineNumbers { get; }

    /// <summary>Whether soft word wrapping is enabled in the raw Markdown editor.</summary>
    bool EditorWordWrap { get; }

    /// <summary>Whether wide Markdown tables in Editor mode render as horizontally scrollable non-wrapping blocks.</summary>
    bool ScrollEditorTables { get; }

    /// <summary>Whether vertical scrolling stays synchronized between editor and preview in split mode.</summary>
    bool SyncScroll { get; }

    /// <summary>Whether Preview renders scaled H1-H3 heading sizes with bottom dividers.</summary>
    bool UseScaledHeadings { get; }

    /// <summary>Whether Preview fetches and renders remote HTTP/HTTPS images.</summary>
    bool LoadRemoteImages { get; }

    /// <summary>Centered Preview reading column width percentage (50, 65, 80, or 100).</summary>
    int PreviewWidthPercent { get; }

    /// <summary>Whether the OS native window frame is enabled instead of the integrated titlebar.</summary>
    bool UseNativeWindowFrame { get; }

    /// <summary>Whether the active theme automatically follows the operating system light or dark preference.</summary>
    bool FollowSystemTheme { get; }

    /// <summary>Whether the heading outline panel is shown in the sidebar.</summary>
    bool ShowOutline { get; }

    /// <summary>Captures a persistable <see cref="WorkbenchSettings"/> snapshot combining current preferences with host window dimensions.</summary>
    /// <param name="windowWidth">Logical window width in pixels.</param>
    /// <param name="windowHeight">Logical window height in pixels.</param>
    /// <param name="fontSizePoints">Active base font size in points.</param>
    WorkbenchSettings CaptureSettings(int windowWidth, int windowHeight, int fontSizePoints);
}
