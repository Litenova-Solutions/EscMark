using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Settings;

namespace EscMark.Workbench.Abstractions.Views.Chrome;

/// <summary>
/// Immutable layout snapshot pairing all menu headers, popup items, window buttons, and status bar buttons with their bounds.
/// </summary>
public sealed class ChromeLayoutSnapshot
{
    /// <summary>Shared empty chrome layout snapshot.</summary>
    public static ChromeLayoutSnapshot Empty { get; } = new()
    {
        MenuHeaders = [],
        WindowButtons = [],
        OpenDropdownRect = PaneRect.Empty,
        DropdownItems = [],
        OpenSubmenuRect = PaneRect.Empty,
        SubmenuItems = [],
        PreviewWidthPopupRect = PaneRect.Empty,
        PreviewWidthItems = [],
        AppearancePopupRect = PaneRect.Empty,
        AppearancePopupItems = [],
        StatusButtons = [],
        TopBarMenusEndX = 0,
        TopBarControlsStartX = 0,
        StatusCenterStartX = 0,
        StatusCenterEndX = 0,
        ViewSegmentGroupRect = PaneRect.Empty,
        UtilitySeparatorX = 0,
    };

    /// <summary>Top-level menu headers paired with their hit-test bounds.</summary>
    public required IReadOnlyList<MenuHeader> MenuHeaders { get; init; }

    /// <summary>Custom window control buttons shown on the right of the integrated titlebar.</summary>
    public required IReadOnlyList<ChromeButton> WindowButtons { get; init; }

    /// <summary>Bounding rectangle of the open dropdown panel, or <see cref="PaneRect.Empty"/> when closed.</summary>
    public required PaneRect OpenDropdownRect { get; init; }

    /// <summary>Entries and bounding rectangles inside the open dropdown panel.</summary>
    public required IReadOnlyList<PopupItem> DropdownItems { get; init; }

    /// <summary>Bounding rectangle of the open cascading submenu, or <see cref="PaneRect.Empty"/> when closed.</summary>
    public required PaneRect OpenSubmenuRect { get; init; }

    /// <summary>Entries and bounding rectangles inside the open cascading submenu.</summary>
    public required IReadOnlyList<PopupItem> SubmenuItems { get; init; }

    /// <summary>Bounding rectangle of the right-click Preview width popup, or <see cref="PaneRect.Empty"/> when closed.</summary>
    public required PaneRect PreviewWidthPopupRect { get; init; }

    /// <summary>Entries and bounding rectangles inside the right-click Preview width popup.</summary>
    public required IReadOnlyList<PopupItem> PreviewWidthItems { get; init; }

    /// <summary>Bounding rectangle of the bottom-left Appearance popup, or <see cref="PaneRect.Empty"/> when closed.</summary>
    public PaneRect AppearancePopupRect { get; init; } = PaneRect.Empty;

    /// <summary>Entries and bounding rectangles inside the bottom-left Appearance popup.</summary>
    public IReadOnlyList<PopupItem> AppearancePopupItems { get; init; } = [];

    /// <summary>Clickable buttons positioned along the bottom status bar.</summary>
    public required IReadOnlyList<ChromeButton> StatusButtons { get; init; }

    /// <summary>Right edge of the top-left menu headers.</summary>
    public required int TopBarMenusEndX { get; init; }

    /// <summary>Left edge of the top-right window control buttons.</summary>
    public required int TopBarControlsStartX { get; init; }

    /// <summary>Horizontal pixel coordinate where the center status text starts.</summary>
    public required int StatusCenterStartX { get; init; }

    /// <summary>Horizontal pixel coordinate where the right button cluster begins.</summary>
    public required int StatusCenterEndX { get; init; }

    /// <summary>Bounding rectangle enclosing the segmented view switcher group.</summary>
    public required PaneRect ViewSegmentGroupRect { get; init; }

    /// <summary>X coordinate of the vertical divider separating view switcher buttons from utility icon buttons.</summary>
    public required int UtilitySeparatorX { get; init; }
}
