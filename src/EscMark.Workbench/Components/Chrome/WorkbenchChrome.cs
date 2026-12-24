using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Components.Chrome;

/// <summary>
/// Domain aggregate root owning chrome layout snapshots, open menu state, hover targets, mode prompts, status messages, and cursor shape.
/// </summary>
internal sealed class WorkbenchChrome : IChromeView
{
    private readonly ChromeLayoutComposer _composer;

    /// <summary>Initializes the chrome aggregate with its layout composer.</summary>
    public WorkbenchChrome(ChromeLayoutComposer composer)
    {
        ArgumentNullException.ThrowIfNull(composer);
        _composer = composer;
    }

    /// <summary>Underlying layout composer for popup and chrome hit-testing.</summary>
    public ChromeLayoutComposer Composer => _composer;

    /// <inheritdoc />
    public ChromeLayoutSnapshot Snapshot => _composer.Snapshot;

    /// <inheritdoc />
    public HoverState Hover { get; private set; } = HoverState.Empty;

    /// <inheritdoc />
    public PaneFocus Focus { get; private set; } = PaneFocus.Preview;

    /// <inheritdoc />
    public SessionMode Mode { get; private set; } = SessionMode.Browse;

    /// <inheritdoc />
    public bool ShowTopBar { get; private set; } = true;

    /// <inheritdoc />
    public MenuId? OpenMenuId { get; private set; }

    /// <inheritdoc />
    public int? OpenSubmenuParentIndex { get; private set; }

    /// <inheritdoc />
    public bool IsPreviewWidthPopupOpen { get; private set; }

    /// <inheritdoc />
    public bool IsAppearancePopupOpen { get; private set; }

    /// <inheritdoc />
    public string CommandText { get; private set; } = string.Empty;

    /// <inheritdoc />
    public string SearchPromptText { get; private set; } = string.Empty;

    /// <inheritdoc />
    public string StatusMessage { get; private set; } = string.Empty;

    /// <inheritdoc />
    public PointerCursor CursorShape { get; private set; } = PointerCursor.Arrow;

    /// <summary>Rebuilds the immutable <see cref="ChromeLayoutSnapshot"/> from the current workbench state.</summary>
    public void RebuildSnapshot(ChromeState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _composer.Rebuild(state);
    }

    /// <summary>Replaces the active hover state and returns whether it changed.</summary>
    public bool SetHover(HoverState next)
    {
        ArgumentNullException.ThrowIfNull(next);
        if (Hover.IsEquivalentTo(next))
        {
            return false;
        }

        Hover = next;
        return true;
    }

    /// <summary>Sets the focused workspace pane.</summary>
    public void SetFocus(PaneFocus focus) => Focus = focus;

    /// <summary>Sets the modal session interaction mode.</summary>
    public void SetMode(SessionMode mode) => Mode = mode;

    /// <summary>Sets whether the top menu bar is visible.</summary>
    public void SetShowTopBar(bool show) => ShowTopBar = show;

    /// <summary>Opens a top-level menu dropdown and optionally a cascading submenu.</summary>
    public void OpenMenu(MenuId? menuId, int? submenuParentIndex = null)
    {
        OpenMenuId = menuId;
        OpenSubmenuParentIndex = menuId is not null ? submenuParentIndex : null;
        if (menuId is not null)
        {
            IsPreviewWidthPopupOpen = false;
            IsAppearancePopupOpen = false;
        }
    }

    /// <summary>Sets the open cascading submenu parent index.</summary>
    public void SetOpenSubmenuParentIndex(int? index) => OpenSubmenuParentIndex = index;

    /// <summary>Closes any open top-level menu dropdown and cascading submenu.</summary>
    public void CloseMenus()
    {
        OpenMenuId = null;
        OpenSubmenuParentIndex = null;
        IsPreviewWidthPopupOpen = false;
        IsAppearancePopupOpen = false;
    }

    /// <summary>Sets whether the right-click Preview width selector popup is open.</summary>
    public void SetPreviewWidthPopupOpen(bool isOpen)
    {
        IsPreviewWidthPopupOpen = isOpen;
        if (isOpen)
        {
            OpenMenuId = null;
            OpenSubmenuParentIndex = null;
            IsAppearancePopupOpen = false;
        }
    }

    /// <summary>Sets whether the bottom-left Appearance (theme and style) popup is open.</summary>
    public void SetAppearancePopupOpen(bool isOpen)
    {
        IsAppearancePopupOpen = isOpen;
        if (isOpen)
        {
            OpenMenuId = null;
            OpenSubmenuParentIndex = null;
            IsPreviewWidthPopupOpen = false;
        }
    }

    /// <summary>Updates the ex-command prompt text.</summary>
    public void SetCommandText(string text) => CommandText = text ?? string.Empty;

    /// <summary>Updates the inline search prompt text.</summary>
    public void SetSearchPromptText(string text) => SearchPromptText = text ?? string.Empty;

    /// <summary>Sets the transient status bar message.</summary>
    public void SetStatusMessage(string message) => StatusMessage = message ?? string.Empty;

    /// <summary>Updates the desired pointer cursor shape.</summary>
    public void SetCursorShape(PointerCursor shape) => CursorShape = shape;

    /// <summary>Returns whether (<paramref name="x"/>, <paramref name="y"/>) hits any top-bar menu header or window button.</summary>
    public bool HitTestTopBarControl(int x, int y)
        => _composer.HitTestMenuHeader(x, y) is not null
           || _composer.HitTestWindowButton(x, y) is not null;
}
