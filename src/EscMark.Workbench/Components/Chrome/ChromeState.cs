using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Layout;

namespace EscMark.Workbench.Components.Chrome;

/// <summary>
/// Input state snapshot consumed by <see cref="MenuBar"/>, <see cref="StatusBar"/>, and <see cref="ChromeLayoutComposer"/>.
/// </summary>
internal sealed class ChromeState
{
    public required WorkspaceLayout Geometry { get; init; }
    public required UiStyle Style { get; init; }
    public required ViewMode ViewMode { get; init; }
    public required string ActiveThemeName { get; init; }
    public required bool IsLightTheme { get; init; }
    public required bool ShowFileTree { get; init; }
    public required bool ShowOutline { get; init; }
    public required bool FollowSystemTheme { get; init; }
    public required bool ShowLineNumbers { get; init; }
    public required bool WordWrapEditor { get; init; }
    public required bool ScrollEditorTables { get; init; }
    public required bool SyncScrolling { get; init; }
    public required bool ScaledHeadings { get; init; }
    public required bool LoadRemoteImages { get; init; }
    public required int PreviewWidthPercent { get; init; }
    public required bool UseNativeWindowFrame { get; init; }
    public required bool HasUnsavedChanges { get; init; }
    public required bool IsHelpOpen { get; init; }
    public required bool IsLinkPickerOpen { get; init; }
    public required bool IsFindBarOpen { get; init; }
    public IReadOnlyList<string> RecentFiles { get; init; } = [];
    public MenuId? OpenMenuId { get; init; }
    public int? OpenSubmenuParentIndex { get; init; }
    public required bool IsPreviewWidthPopupOpen { get; init; }
    public required bool IsAppearancePopupOpen { get; init; }
}
