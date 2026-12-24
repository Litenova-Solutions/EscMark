using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Abstractions.Views.Chrome;

/// <summary>
/// Read-only view of top/bottom chrome layout, open menus, hover targets, mode prompts, status message, and pointer cursor.
/// </summary>
public interface IChromeView
{
    /// <summary>Immutable layout snapshot pairing chrome controls with their physical-pixel bounding rectangles.</summary>
    ChromeLayoutSnapshot Snapshot { get; }

    /// <summary>Active pointer hover targets across chrome, scrollbars, inline controls, and dialogs.</summary>
    HoverState Hover { get; }

    /// <summary>Currently focused workspace pane.</summary>
    PaneFocus Focus { get; }

    /// <summary>Current modal interaction mode.</summary>
    SessionMode Mode { get; }

    /// <summary>Whether the top menu bar is currently visible.</summary>
    bool ShowTopBar { get; }

    /// <summary>Identifier of the open top-level menu dropdown, if any.</summary>
    MenuId? OpenMenuId { get; }

    /// <summary>Parent dropdown row index whose cascading submenu is open, if any.</summary>
    int? OpenSubmenuParentIndex { get; }

    /// <summary>Whether the right-click Preview width selector popup is open.</summary>
    bool IsPreviewWidthPopupOpen { get; }

    /// <summary>Whether the bottom-left Appearance (theme and style) popup is open.</summary>
    bool IsAppearancePopupOpen { get; }

    /// <summary>Current ex-command prompt text (without leading colon).</summary>
    string CommandText { get; }

    /// <summary>Current inline search prompt text (without leading slash).</summary>
    string SearchPromptText { get; }

    /// <summary>Transient status message displayed in the bottom status bar.</summary>
    string StatusMessage { get; }

    /// <summary>Desired pointer cursor shape for the current hover or drag state.</summary>
    PointerCursor CursorShape { get; }
}
