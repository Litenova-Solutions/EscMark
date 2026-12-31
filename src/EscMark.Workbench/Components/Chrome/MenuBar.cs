using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Theming;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Layout;

namespace EscMark.Workbench.Components.Chrome;

/// <summary>
/// Stateful top menu bar owning menu groups, typed header bounds, window control buttons, and open dropdown/submenu popups.
/// </summary>
internal sealed class MenuBar
{
    private static readonly (BuiltInTheme Theme, string Label)[] BuiltInThemes =
    [
        (BuiltInTheme.JetBrainsRiderDark, "JetBrains Rider Dark"),
        (BuiltInTheme.JetBrainsRiderLight, "JetBrains Rider Light"),
        (BuiltInTheme.TerminalDark, "Terminal Dark"),
        (BuiltInTheme.TerminalLight, "Terminal Light"),
        (BuiltInTheme.ShadcnDark, "Shadcn Dark"),
        (BuiltInTheme.ShadcnLight, "Shadcn Light"),
    ];

    private readonly PopupMenuLayout _popupLayout;
    private readonly List<MenuHeader> _headers = [];
    private readonly List<ChromeButton> _windowButtons = [];
    private IReadOnlyList<PopupItem> _dropdownItems = [];
    private IReadOnlyList<PopupItem> _submenuItems = [];

    /// <summary>Creates a new top menu bar using <paramref name="popupLayout"/> for dropdown and submenu placement.</summary>
    /// <param name="popupLayout">Shared popup layout calculator.</param>
    public MenuBar(PopupMenuLayout popupLayout)
    {
        ArgumentNullException.ThrowIfNull(popupLayout);
        _popupLayout = popupLayout;
    }

    /// <summary>Top-level menu headers paired with typed identifiers and hit-test bounds.</summary>
    public IReadOnlyList<MenuHeader> MenuHeaders => _headers;

    /// <summary>Custom window control buttons shown on the right of the integrated titlebar.</summary>
    public IReadOnlyList<ChromeButton> WindowButtons => _windowButtons;

    /// <summary>Bounding rectangle of the open dropdown panel, or <see cref="PaneRect.Empty"/> when closed.</summary>
    public PaneRect OpenDropdownRect { get; private set; }

    /// <summary>Paired entries inside the open dropdown panel.</summary>
    public IReadOnlyList<PopupItem> DropdownItems => _dropdownItems;

    /// <summary>Bounding rectangle of the open cascading submenu, or <see cref="PaneRect.Empty"/> when closed.</summary>
    public PaneRect OpenSubmenuRect { get; private set; }

    /// <summary>Paired entries inside the open cascading submenu.</summary>
    public IReadOnlyList<PopupItem> SubmenuItems => _submenuItems;

    /// <summary>Right edge of the top-left menu headers.</summary>
    public int TopBarMenusEndX { get; private set; }

    /// <summary>Left edge of the top-right window control buttons.</summary>
    public int TopBarControlsStartX { get; private set; }

    /// <summary>Rebuilds top-level menus, header hit bounds, window controls, and open popup layouts.</summary>
    /// <param name="state">Current chrome input state.</param>
    public void Rebuild(ChromeState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _headers.Clear();
        _windowButtons.Clear();
        _dropdownItems = [];
        _submenuItems = [];
        OpenDropdownRect = PaneRect.Empty;
        OpenSubmenuRect = PaneRect.Empty;

        WorkspaceLayout geometry = state.Geometry;
        PaneRect bar = geometry.TopBarRect;
        if (!bar.IsVisible)
        {
            TopBarMenusEndX = 0;
            TopBarControlsStartX = geometry.ViewportWidthPx;
            return;
        }

        IReadOnlyList<TopMenuGroup> groups = CreateMenuGroups(state);
        BuildHeaders(groups, bar, geometry.CellWidthPx);
        BuildWindowButtons(state.UseNativeWindowFrame, bar, geometry.CellWidthPx);
        BuildOpenPopups(state, bar);
    }

    /// <summary>Returns the top-level menu identifier under (<paramref name="x"/>, <paramref name="y"/>), or <see langword="null"/>.</summary>
    public MenuId? HitTestHeader(int x, int y)
    {
        for (int i = 0; i < _headers.Count; i++)
        {
            if (_headers[i].Bounds.Contains(x, y))
            {
                return _headers[i].Id;
            }
        }

        return null;
    }

    /// <summary>Returns the dropdown item under (<paramref name="x"/>, <paramref name="y"/>), or <see langword="null"/>.</summary>
    public PopupItem? HitTestDropdownItem(int x, int y)
        => _popupLayout.HitTest(OpenDropdownRect, _dropdownItems, x, y);

    /// <summary>Returns the submenu item under (<paramref name="x"/>, <paramref name="y"/>), or <see langword="null"/>.</summary>
    public PopupItem? HitTestSubmenuItem(int x, int y)
        => _popupLayout.HitTest(OpenSubmenuRect, _submenuItems, x, y);

    /// <summary>Returns the window control button under (<paramref name="x"/>, <paramref name="y"/>), or <see langword="null"/>.</summary>
    public ChromeButton? HitTestWindowButton(int x, int y)
    {
        for (int i = 0; i < _windowButtons.Count; i++)
        {
            if (_windowButtons[i].Bounds.Contains(x, y))
            {
                return _windowButtons[i];
            }
        }

        return null;
    }

    private void BuildHeaders(IReadOnlyList<TopMenuGroup> groups, PaneRect bar, int cellW)
    {
        int x = bar.X + 6;
        int h = Math.Max(1, bar.Height - 6);
        for (int i = 0; i < groups.Count; i++)
        {
            int w = (groups[i].Title.Length * cellW) + (cellW * 2);
            _headers.Add(new MenuHeader
            {
                Id = new MenuId(i),
                Group = groups[i],
                Bounds = new PaneRect(x, bar.Y + 3, w, h),
            });
            x += w + 2;
        }

        TopBarMenusEndX = x + 6;
    }

    private void BuildWindowButtons(bool useNativeFrame, PaneRect bar, int cellW)
    {
        if (useNativeFrame)
        {
            TopBarControlsStartX = bar.Right - 8;
            return;
        }

        int btnW = Math.Max(32, (cellW * 3) + 4);
        int btnH = Math.Max(1, bar.Height - 6);
        int btnY = bar.Y + 5;
        int rightX = bar.Right - 7;

        rightX -= btnW;
        _windowButtons.Add(CreateWindowButton("Close", ChromeIcon.WindowClose, new WindowCommand.Close(), new PaneRect(rightX, btnY, btnW, btnH), isAccent: true));
        rightX -= btnW + 2;
        _windowButtons.Add(CreateWindowButton("Maximize / Restore", ChromeIcon.WindowMaximize, new WindowCommand.ToggleMaximize(), new PaneRect(rightX, btnY, btnW, btnH), isAccent: false));
        rightX -= btnW + 2;
        _windowButtons.Add(CreateWindowButton("Minimize", ChromeIcon.WindowMinimize, new WindowCommand.Minimize(), new PaneRect(rightX, btnY, btnW, btnH), isAccent: false));
        TopBarControlsStartX = rightX - 10;
    }

    private void BuildOpenPopups(ChromeState state, PaneRect bar)
    {
        if (state.OpenMenuId is not { } openId || (uint)openId.Value >= (uint)_headers.Count)
        {
            return;
        }

        MenuHeader header = _headers[openId.Value];
        IReadOnlyList<MenuItemEntry> items = header.Group.Items;
        (OpenDropdownRect, _dropdownItems) = _popupLayout.BuildPopupList(items, header.Bounds.X, bar.Bottom, state.Geometry);

        if (state.OpenSubmenuParentIndex is { } parentIdx
            && (uint)parentIdx < (uint)items.Count
            && items[parentIdx].SubItems is { Count: > 0 } subItems
            && parentIdx < _dropdownItems.Count)
        {
            PaneRect parentRow = _dropdownItems[parentIdx].Bounds;
            (OpenSubmenuRect, _submenuItems) = _popupLayout.BuildPopupList(subItems, OpenDropdownRect.Right - 2, parentRow.Y - 4, state.Geometry);
        }
    }

    private IReadOnlyList<TopMenuGroup> CreateMenuGroups(ChromeState state) =>
    [
        CreateFileMenu(state),
        CreateEditMenu(),
        CreateViewMenu(state),
        CreateGoMenu(),
        CreateHelpMenu(),
    ];

    private static TopMenuGroup CreateFileMenu(ChromeState state) => new()
    {
        Title = "File",
        Items =
        [
            Item("New Untitled", "Ctrl+N", new DocumentCommand.NewUntitled()),
            Item("New File in Workspace...", "a", new DocumentCommand.NewFile()),
            Item("Open File...", "Ctrl+O", new DocumentCommand.OpenFile()),
            Item("Open Folder...", "Ctrl+Shift+O", new DocumentCommand.OpenFolder()),
            Submenu("Recent Files", CreateRecentFilesSubmenu(state.RecentFiles)),
            MenuItemEntry.Separator,
            Item("Save", "Ctrl+S", new DocumentCommand.Save()),
            Item("Save As...", "Ctrl+Shift+S", new DocumentCommand.SaveAs()),
            Item("Reload from Disk", string.Empty, new DocumentCommand.Reload()),
            Submenu("Export", CreateExportSubmenu()),
            MenuItemEntry.Separator,
            Item("Close Tab", "Ctrl+W", new DocumentCommand.CloseTab()),
            Item("Quit", "Ctrl+Q", new WindowCommand.Quit()),
        ],
    };

    private static TopMenuGroup CreateEditMenu() => new()
    {
        Title = "Edit",
        Items =
        [
            Item("Undo", "Ctrl+Z", new DocumentCommand.Undo()),
            Item("Redo", "Ctrl+Y", new DocumentCommand.Redo()),
            MenuItemEntry.Separator,
            Item("Copy", "Ctrl+C", new DocumentCommand.Copy()),
            Item("Paste", "Ctrl+V", new DocumentCommand.Paste()),
            MenuItemEntry.Separator,
            Submenu("Format", CreateFormatSubmenu()),
            Item("Format Tables", "Ctrl+Alt+L", new DocumentCommand.FormatTables()),
            Item("Find...", "Ctrl+F", new ViewCommand.Find()),
            Item("Find & Replace...", "Ctrl+H", new ViewCommand.FindAndReplace()),
            Item("Search Workspace...", "Ctrl+Shift+F", new ViewCommand.SearchWorkspace()),
        ],
    };

    private TopMenuGroup CreateViewMenu(ChromeState state) => new()
    {
        Title = "View",
        Items =
        [
            Submenu("Layout", CreateLayoutSubmenu(state.ViewMode)),
            Submenu("Preview Width", _popupLayout.BuildPreviewWidthItems(state.PreviewWidthPercent)),
            Submenu("Style", CreateStyleSubmenu(state.Style)),
            Submenu("Theme", CreateThemeSubmenu(state.ActiveThemeName)),
            Submenu("Zoom", CreateZoomSubmenu()),
            MenuItemEntry.Separator,
            Item("File Tree", "Ctrl+B", new ViewCommand.ToggleTree(), state.ShowFileTree),
            Item("Document Outline", "Ctrl+Shift+M", new ViewCommand.ToggleOutline(), state.ShowOutline),
            Item("Follow System Theme", string.Empty, new ViewCommand.ToggleFollowSystemTheme(), state.FollowSystemTheme),
            Item("Line Numbers", string.Empty, new ViewCommand.ToggleLineNumbers(), state.ShowLineNumbers),
            Item("Editor Word Wrap", string.Empty, new ViewCommand.ToggleWordWrap(), state.WordWrapEditor),
            Item("Scrollable Blocks", string.Empty, new ViewCommand.ToggleScrollEditorTables(), state.ScrollEditorTables),
            Item("Sync Scrolling", string.Empty, new ViewCommand.ToggleSyncScrolling(), state.SyncScrolling),
            Item("Scaled Headings", string.Empty, new ViewCommand.ToggleScaledHeadings(), state.ScaledHeadings),
            Item("Remote Images", string.Empty, new ViewCommand.ToggleLoadRemoteImages(), state.LoadRemoteImages),
            Item("Native Window Frame", string.Empty, new WindowCommand.ToggleNativeFrame(), state.UseNativeWindowFrame),
        ],
    };

    private static TopMenuGroup CreateGoMenu() => new()
    {
        Title = "Go",
        Items =
        [
            Item("Back", "Alt+Left", new NavigationCommand.GoBack()),
            Item("Forward", "Alt+Right", new NavigationCommand.GoForward()),
            MenuItemEntry.Separator,
            Item("Find File...", "Ctrl+P", new DocumentCommand.FindFile()),
            Item("Open Link...", "o", new NavigationCommand.OpenLinks()),
            MenuItemEntry.Separator,
            Item("Previous Heading", "[", new NavigationCommand.PrevHeading()),
            Item("Next Heading", "]", new NavigationCommand.NextHeading()),
        ],
    };

    private static TopMenuGroup CreateHelpMenu() => new()
    {
        Title = "Help",
        Items =
        [
            Item("Keyboard & Mouse Reference", "?", new DialogCommand.ShowHelp()),
            MenuItemEntry.Separator,
            Item("About EscMark", string.Empty, new DialogCommand.ShowAbout()),
        ],
    };

    private static IReadOnlyList<MenuItemEntry> CreateStyleSubmenu(UiStyle activeStyle) =>
    [
        Item("Flat", string.Empty, new ThemeCommand.SetStyle { Style = UiStyle.Flat }, activeStyle == UiStyle.Flat),
        Item("Classic TUI", string.Empty, new ThemeCommand.SetStyle { Style = UiStyle.ClassicTui }, activeStyle == UiStyle.ClassicTui),
        Item("Islands", string.Empty, new ThemeCommand.SetStyle { Style = UiStyle.Islands }, activeStyle == UiStyle.Islands),
        Item("Shadcn", string.Empty, new ThemeCommand.SetStyle { Style = UiStyle.Shadcn }, activeStyle == UiStyle.Shadcn),
    ];

    private static IReadOnlyList<MenuItemEntry> CreateThemeSubmenu(string activeThemeName)
    {
        var items = new List<MenuItemEntry>(BuiltInThemes.Length + 2);
        for (int i = 0; i < BuiltInThemes.Length; i++)
        {
            if (i == 2 || i == 4)
            {
                items.Add(MenuItemEntry.Separator);
            }

            (BuiltInTheme theme, string label) = BuiltInThemes[i];
            items.Add(Item(label, string.Empty, new ThemeCommand.SelectBuiltInTheme { Theme = theme }, activeThemeName.Equals(label, StringComparison.OrdinalIgnoreCase)));
        }

        return items;
    }

    private static IReadOnlyList<MenuItemEntry> CreateLayoutSubmenu(ViewMode mode) =>
    [
        Item("Preview Only", ":preview", new ViewCommand.SetViewMode { Mode = ViewMode.Preview }, mode == ViewMode.Preview),
        Item("Split Horizontal", "Space+p", new ViewCommand.SetViewMode { Mode = ViewMode.SplitHorizontal }, mode == ViewMode.SplitHorizontal),
        Item("Split Vertical", "Space+s", new ViewCommand.SetViewMode { Mode = ViewMode.SplitVertical }, mode == ViewMode.SplitVertical),
        Item("Editor Only", "e", new ViewCommand.SetViewMode { Mode = ViewMode.Editor }, mode == ViewMode.Editor),
    ];

    private static IReadOnlyList<MenuItemEntry> CreateZoomSubmenu() =>
    [
        Item("Zoom In", "Ctrl++", new ViewCommand.ZoomIn()),
        Item("Zoom Out", "Ctrl+-", new ViewCommand.ZoomOut()),
        MenuItemEntry.Separator,
        Item("Reset Zoom", "Ctrl+0", new ViewCommand.ZoomReset()),
    ];

    private static IReadOnlyList<MenuItemEntry> CreateRecentFilesSubmenu(IReadOnlyList<string> recentFiles)
    {
        if (recentFiles.Count == 0)
        {
            return [Item("(No recent files)", string.Empty, WorkbenchCommand.NoOp)];
        }

        int count = Math.Min(recentFiles.Count, 10);
        var items = new MenuItemEntry[count];
        for (int i = 0; i < count; i++)
        {
            string path = recentFiles[i];
            string label = Path.GetFileName(path);
            if (string.IsNullOrEmpty(label))
            {
                label = path;
            }

            items[i] = Item(label, string.Empty, new DocumentCommand.OpenRecentFile { FilePath = path });
        }

        return items;
    }

    private static IReadOnlyList<MenuItemEntry> CreateExportSubmenu() =>
    [
        Item("Standalone HTML...", string.Empty, new DocumentCommand.ExportHtml()),
        Item("PDF Document...", string.Empty, new DocumentCommand.ExportPdf()),
    ];

    private static IReadOnlyList<MenuItemEntry> CreateFormatSubmenu() =>
    [
        Item("Bold", "Ctrl+Shift+B", new DocumentCommand.FormatBold()),
        Item("Italic", "Ctrl+I", new DocumentCommand.FormatItalic()),
        Item("Inline Code", "Ctrl+E", new DocumentCommand.FormatInlineCode()),
        Item("Insert Link", "Ctrl+K", new DocumentCommand.InsertLink()),
    ];

    private static MenuItemEntry Item(string label, string shortcut, WorkbenchCommand command, bool isChecked = false)
        => new() { Label = label, Shortcut = shortcut, Command = command, IsChecked = isChecked };

    private static MenuItemEntry Submenu(string label, IReadOnlyList<MenuItemEntry> subItems)
        => new() { Label = label, Shortcut = string.Empty, Command = WorkbenchCommand.NoOp, SubItems = subItems };

    private static ChromeButton CreateWindowButton(string tooltip, ChromeIcon icon, WorkbenchCommand command, PaneRect bounds, bool isAccent)
        => new() { Label = string.Empty, Tooltip = tooltip, Icon = icon, Command = command, Bounds = bounds, IsAccent = isAccent };
}
