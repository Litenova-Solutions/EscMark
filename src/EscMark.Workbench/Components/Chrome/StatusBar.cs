using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Components.Chrome;

/// <summary>
/// Stateful bottom status bar owning utility buttons, segmented view switcher geometry, and the Preview width popup.
/// </summary>
internal sealed class StatusBar
{
    private readonly PopupMenuLayout _popupLayout;
    private readonly List<ChromeButton> _buttons = [];
    private IReadOnlyList<PopupItem> _previewWidthItems = [];
    private IReadOnlyList<PopupItem> _appearancePopupItems = [];

    /// <summary>Creates a new status bar using <paramref name="popupLayout"/> for the Preview width popup.</summary>
    /// <param name="popupLayout">Shared popup layout calculator.</param>
    public StatusBar(PopupMenuLayout popupLayout)
    {
        ArgumentNullException.ThrowIfNull(popupLayout);
        _popupLayout = popupLayout;
    }

    /// <summary>Clickable buttons positioned along the bottom status bar.</summary>
    public IReadOnlyList<ChromeButton> StatusButtons => _buttons;

    /// <summary>Horizontal pixel coordinate where the center status text starts.</summary>
    public int StatusCenterStartX { get; private set; }

    /// <summary>Horizontal pixel coordinate where the right button cluster begins.</summary>
    public int StatusCenterEndX { get; private set; }

    /// <summary>Bounding rectangle enclosing the segmented view switcher group.</summary>
    public PaneRect ViewSegmentGroupRect { get; private set; }

    /// <summary>X coordinate of the vertical divider separating view switcher buttons from utility icon buttons.</summary>
    public int UtilitySeparatorX { get; private set; }

    /// <summary>Bounding rectangle of the right-click Preview width popup, or <see cref="PaneRect.Empty"/> when closed.</summary>
    public PaneRect PreviewWidthPopupRect { get; private set; }

    /// <summary>Paired entries inside the right-click Preview width popup.</summary>
    public IReadOnlyList<PopupItem> PreviewWidthItems => _previewWidthItems;

    /// <summary>Bounding rectangle of the bottom-left Appearance popup, or <see cref="PaneRect.Empty"/> when closed.</summary>
    public PaneRect AppearancePopupRect { get; private set; }

    /// <summary>Paired entries inside the bottom-left Appearance popup.</summary>
    public IReadOnlyList<PopupItem> AppearancePopupItems => _appearancePopupItems;

    /// <summary>Rebuilds bottom status bar buttons and upward popup layouts.</summary>
    /// <param name="state">Current chrome input state.</param>
    public void Rebuild(ChromeState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _buttons.Clear();
        _previewWidthItems = [];
        _appearancePopupItems = [];
        ViewSegmentGroupRect = PaneRect.Empty;
        PreviewWidthPopupRect = PaneRect.Empty;
        AppearancePopupRect = PaneRect.Empty;
        UtilitySeparatorX = 0;

        PaneRect bar = state.Geometry.StatusBarRect;
        if (!bar.IsVisible)
        {
            return;
        }

        BuildButtons(state, bar);
        BuildPreviewWidthPopup(state, bar);
        BuildAppearancePopup(state, bar);
    }

    /// <summary>Returns the status bar button under (<paramref name="x"/>, <paramref name="y"/>), or <see langword="null"/>.</summary>
    public ChromeButton? HitTestStatusButton(int x, int y)
    {
        for (int i = 0; i < _buttons.Count; i++)
        {
            if (_buttons[i].Bounds.Contains(x, y))
            {
                return _buttons[i];
            }
        }

        return null;
    }

    /// <summary>Returns the Preview width popup item under (<paramref name="x"/>, <paramref name="y"/>), or <see langword="null"/>.</summary>
    public PopupItem? HitTestPreviewWidthItem(int x, int y)
        => _popupLayout.HitTest(PreviewWidthPopupRect, _previewWidthItems, x, y);

    /// <summary>Returns the Appearance popup item under (<paramref name="x"/>, <paramref name="y"/>), or <see langword="null"/>.</summary>
    public PopupItem? HitTestAppearancePopupItem(int x, int y)
        => _popupLayout.HitTest(AppearancePopupRect, _appearancePopupItems, x, y);

    private void BuildButtons(ChromeState state, PaneRect bar)
    {
        int cellW = state.Geometry.CellWidthPx;
        int cellH = state.Geometry.CellHeightPx;
        int marginY = 5;
        int btnY = bar.Y + marginY;
        int btnH = Math.Max(22, bar.Height - (marginY * 2));
        int iconSize = WorkbenchMetrics.ComputeIconSizePx(cellH);
        const int gap = 6;

        int leftX = bar.X + 8;
        int sidebarW = iconSize + 16;
        _buttons.Add(new ChromeButton
        {
            Label = string.Empty,
            Tooltip = "Toggle File Tree (Ctrl+B)",
            Icon = ChromeIcon.Sidebar,
            Command = new ViewCommand.ToggleTree(),
            Bounds = new PaneRect(leftX, btnY, sidebarW, btnH),
            IsActive = state.ShowFileTree,
        });
        leftX += sidebarW + gap;

        string themeLabel = state.ActiveThemeName;
        int themeW = iconSize + (themeLabel.Length * cellW) + 24;
        _buttons.Add(new ChromeButton
        {
            Label = themeLabel,
            Tooltip = "Switch Theme & Style | Right-click to toggle Dark/Light",
            Icon = state.IsLightTheme ? ChromeIcon.LightMode : ChromeIcon.DarkMode,
            Command = new ThemeCommand.ToggleAppearancePopup(),
            Bounds = new PaneRect(leftX, btnY, themeW, btnH),
            IsActive = state.IsAppearancePopupOpen,
        });
        leftX += themeW + gap;

        if (state.HasUnsavedChanges)
        {
            const string saveLabel = "Save";
            int saveW = iconSize + (saveLabel.Length * cellW) + 20;
            _buttons.Add(new ChromeButton
            {
                Label = saveLabel,
                Tooltip = "Save Changes (Ctrl+S)",
                Icon = ChromeIcon.Save,
                Command = new DocumentCommand.Save(),
                Bounds = new PaneRect(leftX, btnY, saveW, btnH),
                IsActive = true,
                IsAccent = true,
            });
            leftX += saveW + gap;
        }

        StatusCenterStartX = leftX + 8;
        int rightX = BuildUtilityButtons(state, bar.Right - 8, btnY, btnH, iconSize, gap);
        UtilitySeparatorX = rightX - 3;
        rightX -= 12;

        int segRightEdge = rightX;
        rightX = BuildViewModeSegments(state, rightX, btnY, btnH, iconSize, cellW);
        ViewSegmentGroupRect = new PaneRect(rightX, btnY, Math.Max(1, segRightEdge - rightX), btnH);
        StatusCenterEndX = rightX - 12;
    }

    private int BuildUtilityButtons(ChromeState state, int rightX, int btnY, int btnH, int iconSize, int gap)
    {
        rightX = AddRightButton(rightX, btnY, btnH, iconSize, gap, string.Empty, "Shortcuts & Help (?)", ChromeIcon.Help, new DialogCommand.ShowHelp(), state.IsHelpOpen);

        ChromeIcon themeIcon = state.IsLightTheme ? ChromeIcon.DarkMode : ChromeIcon.LightMode;
        string themeTip = state.IsLightTheme ? "Switch to Dark Mode" : "Switch to Light Mode";
        rightX = AddRightButton(rightX, btnY, btnH, iconSize, gap, string.Empty, themeTip, themeIcon, new ThemeCommand.ToggleDarkLight(), false);

        rightX = AddRightButton(rightX, btnY, btnH, iconSize, gap, string.Empty, "Links (o)", ChromeIcon.Links, new NavigationCommand.OpenLinks(), state.IsLinkPickerOpen);
        return AddRightButton(rightX, btnY, btnH, iconSize, gap, string.Empty, "Find (Ctrl+F)", ChromeIcon.Search, new ViewCommand.Find(), state.IsFindBarOpen);
    }

    private int BuildViewModeSegments(ChromeState state, int rightX, int btnY, int btnH, int iconSize, int cellW)
    {
        ViewMode mode = state.ViewMode;
        rightX = AddRightButton(rightX, btnY, btnH, iconSize, 1, "Edit", "Editor Only (e)", ChromeIcon.ViewEditor, new ViewCommand.SetViewMode { Mode = ViewMode.Editor }, mode == ViewMode.Editor, cellW);
        string splitVTip = mode == ViewMode.SplitVertical ? "Reset Split V to 50/50" : "Split Vertical (Space+s)";
        rightX = AddRightButton(rightX, btnY, btnH, iconSize, 1, "Split V", splitVTip, ChromeIcon.ViewSplitVertical, new ViewCommand.SetViewMode { Mode = ViewMode.SplitVertical }, mode == ViewMode.SplitVertical, cellW);
        string splitHTip = mode == ViewMode.SplitHorizontal ? "Reset Split H to 50/50" : "Split Horizontal (Space+p)";
        rightX = AddRightButton(rightX, btnY, btnH, iconSize, 1, "Split H", splitHTip, ChromeIcon.ViewSplitHorizontal, new ViewCommand.SetViewMode { Mode = ViewMode.SplitHorizontal }, mode == ViewMode.SplitHorizontal, cellW);
        string previewLabel = state.PreviewWidthPercent < 100 ? $"Preview {state.PreviewWidthPercent}%" : "Preview";
        return AddRightButton(rightX, btnY, btnH, iconSize, 0, previewLabel, "Preview Only (:preview) | Right-click for width %", ChromeIcon.ViewPreview, new ViewCommand.SetViewMode { Mode = ViewMode.Preview }, mode == ViewMode.Preview, cellW);
    }

    private void BuildPreviewWidthPopup(ChromeState state, PaneRect bar)
    {
        if (!state.IsPreviewWidthPopupOpen)
        {
            return;
        }

        IReadOnlyList<MenuItemEntry> entries = _popupLayout.BuildPreviewWidthItems(state.PreviewWidthPercent);
        PaneRect anchor = FindPreviewButtonBounds(bar);
        int rowH = state.Geometry.CellHeightPx + 5;
        int totalH = 8 + (entries.Count * rowH);
        int anchorY = Math.Max(4, anchor.Y - totalH - 4);
        (PreviewWidthPopupRect, _previewWidthItems) = _popupLayout.BuildPopupList(entries, anchor.X, anchorY, state.Geometry);
    }

    private PaneRect FindPreviewButtonBounds(PaneRect fallback)
    {
        for (int i = 0; i < _buttons.Count; i++)
        {
            if (_buttons[i].Command is ViewCommand.SetViewMode { Mode: ViewMode.Preview })
            {
                return _buttons[i].Bounds;
            }
        }

        return fallback;
    }

    private void BuildAppearancePopup(ChromeState state, PaneRect bar)
    {
        if (!state.IsAppearancePopupOpen)
        {
            return;
        }

        IReadOnlyList<MenuItemEntry> entries = _popupLayout.BuildAppearanceItems(state.ActiveThemeName, state.Style);
        PaneRect anchor = FindAppearanceButtonBounds(bar);
        int rowH = state.Geometry.CellHeightPx + 5;
        int totalH = 8;
        for (int i = 0; i < entries.Count; i++)
        {
            totalH += entries[i].IsSeparator ? 8 : rowH;
        }

        int anchorY = Math.Max(4, anchor.Y - totalH - 4);
        (AppearancePopupRect, _appearancePopupItems) = _popupLayout.BuildPopupList(entries, anchor.X, anchorY, state.Geometry);
    }

    private PaneRect FindAppearanceButtonBounds(PaneRect fallback)
    {
        for (int i = 0; i < _buttons.Count; i++)
        {
            if (_buttons[i].Command is ThemeCommand.ToggleAppearancePopup)
            {
                return _buttons[i].Bounds;
            }
        }

        return fallback;
    }

    private int AddRightButton(
        int rightX,
        int btnY,
        int btnH,
        int iconSize,
        int gap,
        string label,
        string tooltip,
        ChromeIcon icon,
        WorkbenchCommand command,
        bool isActive,
        int cellW = 0)
    {
        int width = label.Length > 0
            ? iconSize + (label.Length * cellW) + 24
            : iconSize + 14;
        int x = rightX - width;
        _buttons.Add(new ChromeButton
        {
            Label = label,
            Tooltip = tooltip,
            Icon = icon,
            Command = command,
            Bounds = new PaneRect(x, btnY, width, btnH),
            IsActive = isActive,
        });
        return x - gap;
    }
}
