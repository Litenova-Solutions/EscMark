using EscMark.Workbench.Abstractions.Views.Chrome;

namespace EscMark.Workbench.Components.Chrome;

/// <summary>
/// Composes <see cref="MenuBar"/>, <see cref="StatusBar"/>, and <see cref="PopupMenuLayout"/> into immutable <see cref="ChromeLayoutSnapshot"/> instances.
/// </summary>
internal sealed class ChromeLayoutComposer
{
    private readonly MenuBar _menuBar;
    private readonly StatusBar _statusBar;

    /// <summary>Creates a new chrome layout composer.</summary>
    public ChromeLayoutComposer()
    {
        var popupLayout = new PopupMenuLayout();
        _menuBar = new MenuBar(popupLayout);
        _statusBar = new StatusBar(popupLayout);
    }

    /// <inheritdoc />
    public ChromeLayoutSnapshot Snapshot { get; private set; } = ChromeLayoutSnapshot.Empty;

    /// <inheritdoc />
    public void Rebuild(ChromeState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _menuBar.Rebuild(state);
        _statusBar.Rebuild(state);

        Snapshot = new ChromeLayoutSnapshot
        {
            MenuHeaders = _menuBar.MenuHeaders.ToArray(),
            WindowButtons = _menuBar.WindowButtons.ToArray(),
            OpenDropdownRect = _menuBar.OpenDropdownRect,
            DropdownItems = _menuBar.DropdownItems,
            OpenSubmenuRect = _menuBar.OpenSubmenuRect,
            SubmenuItems = _menuBar.SubmenuItems,
            PreviewWidthPopupRect = _statusBar.PreviewWidthPopupRect,
            PreviewWidthItems = _statusBar.PreviewWidthItems,
            AppearancePopupRect = _statusBar.AppearancePopupRect,
            AppearancePopupItems = _statusBar.AppearancePopupItems,
            StatusButtons = _statusBar.StatusButtons.ToArray(),
            TopBarMenusEndX = _menuBar.TopBarMenusEndX,
            TopBarControlsStartX = _menuBar.TopBarControlsStartX,
            StatusCenterStartX = _statusBar.StatusCenterStartX,
            StatusCenterEndX = _statusBar.StatusCenterEndX,
            ViewSegmentGroupRect = _statusBar.ViewSegmentGroupRect,
            UtilitySeparatorX = _statusBar.UtilitySeparatorX,
        };
    }

    /// <inheritdoc />
    public MenuId? HitTestMenuHeader(int x, int y) => _menuBar.HitTestHeader(x, y);

    /// <inheritdoc />
    public PopupItem? HitTestDropdownItem(int x, int y) => _menuBar.HitTestDropdownItem(x, y);

    /// <inheritdoc />
    public PopupItem? HitTestSubmenuItem(int x, int y) => _menuBar.HitTestSubmenuItem(x, y);

    /// <inheritdoc />
    public PopupItem? HitTestPreviewWidthItem(int x, int y) => _statusBar.HitTestPreviewWidthItem(x, y);

    /// <inheritdoc />
    public PopupItem? HitTestAppearancePopupItem(int x, int y) => _statusBar.HitTestAppearancePopupItem(x, y);

    /// <inheritdoc />
    public ChromeButton? HitTestWindowButton(int x, int y) => _menuBar.HitTestWindowButton(x, y);

    /// <inheritdoc />
    public ChromeButton? HitTestStatusButton(int x, int y) => _statusBar.HitTestStatusButton(x, y);
}
