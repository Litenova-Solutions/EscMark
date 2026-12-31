using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Theming;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Layout;

namespace EscMark.Workbench.Components.Chrome;

/// <summary>
/// Computes clamped popup list bounds, paired <see cref="PopupItem"/> layouts, and shared preview-width menu items.
/// </summary>
internal sealed class PopupMenuLayout
{
    private const int MinPopupWidthPx = 195;
    private const int SeparatorHeightPx = 8;
    private const int VerticalPaddingPx = 8;

    private static readonly (BuiltInTheme Theme, string Label)[] AppearanceThemes =
    [
        (BuiltInTheme.JetBrainsRiderDark, "Rider Dark"),
        (BuiltInTheme.JetBrainsRiderLight, "Rider Light"),
        (BuiltInTheme.TerminalDark, "Terminal Dark"),
        (BuiltInTheme.TerminalLight, "Terminal Light"),
        (BuiltInTheme.ShadcnDark, "Shadcn Dark"),
        (BuiltInTheme.ShadcnLight, "Shadcn Light"),
    ];

    private static readonly (UiStyle Style, string Label)[] AppearanceStyles =
    [
        (UiStyle.Flat, "Flat"),
        (UiStyle.ClassicTui, "Classic TUI"),
        (UiStyle.Islands, "Islands"),
        (UiStyle.Shadcn, "Shadcn"),
    ];

    /// <summary>
    /// Builds the Appearance popup entries combining built-in themes and UI surface styles.
    /// </summary>
    /// <param name="activeThemeName">Currently active palette name.</param>
    /// <param name="activeStyle">Currently active UI surface style.</param>
    public IReadOnlyList<MenuItemEntry> BuildAppearanceItems(string activeThemeName, UiStyle activeStyle)
    {
        var items = new List<MenuItemEntry>(AppearanceThemes.Length + 1 + AppearanceStyles.Length);
        for (int i = 0; i < AppearanceThemes.Length; i++)
        {
            (BuiltInTheme theme, string label) = AppearanceThemes[i];
            items.Add(new MenuItemEntry
            {
                Label = label,
                Shortcut = string.Empty,
                Command = new ThemeCommand.SelectBuiltInTheme { Theme = theme },
                IsChecked = activeThemeName.Equals(label, StringComparison.OrdinalIgnoreCase),
            });
        }

        items.Add(MenuItemEntry.Separator);

        for (int i = 0; i < AppearanceStyles.Length; i++)
        {
            (UiStyle style, string label) = AppearanceStyles[i];
            items.Add(new MenuItemEntry
            {
                Label = label,
                Shortcut = string.Empty,
                Command = new ThemeCommand.SetStyle { Style = style },
                IsChecked = activeStyle == style,
            });
        }

        return items;
    }

    /// <summary>
    /// Builds the ordered Preview width preset menu entries from <see cref="WorkbenchMetrics.PreviewWidthPresets"/>.
    /// </summary>
    /// <param name="previewWidthPercent">Currently active Preview width percentage.</param>
    public IReadOnlyList<MenuItemEntry> BuildPreviewWidthItems(int previewWidthPercent)
    {
        IReadOnlyList<int> presets = WorkbenchMetrics.PreviewWidthPresets;
        var items = new List<MenuItemEntry>(presets.Count);
        for (int i = presets.Count - 1; i >= 0; i--)
        {
            int percent = presets[i];
            items.Add(new MenuItemEntry
            {
                Label = FormatPreviewWidthLabel(percent),
                Shortcut = string.Empty,
                Command = new ViewCommand.SetPreviewWidth { Percent = percent },
                IsChecked = previewWidthPercent == percent,
            });
        }

        return items;
    }

    /// <summary>
    /// Computes clamped outer bounds and paired row hit-test models for a vertical popup menu list.
    /// </summary>
    /// <param name="entries">Ordered menu entries to lay out.</param>
    /// <param name="anchorX">Preferred left edge in physical pixels.</param>
    /// <param name="anchorY">Preferred top edge in physical pixels.</param>
    /// <param name="geometry">Current workspace pane geometry.</param>
    public (PaneRect Rect, IReadOnlyList<PopupItem> Items) BuildPopupList(
        IReadOnlyList<MenuItemEntry> entries,
        int anchorX,
        int anchorY,
        WorkspaceLayout geometry)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(geometry);

        int cellW = geometry.CellWidthPx;
        int cellH = geometry.CellHeightPx;
        int dropW = MeasurePopupWidth(entries, cellW);
        int rowH = cellH + 5;
        int totalH = MeasurePopupHeight(entries, rowH);

        int dropX = Math.Clamp(anchorX, 2, Math.Max(2, geometry.ViewportWidthPx - dropW - 2));
        int dropY = Math.Clamp(anchorY, 2, Math.Max(2, geometry.ViewportHeightPx - totalH - 2));

        var items = new List<PopupItem>(entries.Count);
        int curY = dropY + 4;
        for (int i = 0; i < entries.Count; i++)
        {
            int h = entries[i].IsSeparator ? SeparatorHeightPx : rowH;
            items.Add(new PopupItem
            {
                Index = i,
                Entry = entries[i],
                Bounds = new PaneRect(dropX + 1, curY, dropW - 2, h),
            });
            curY += h;
        }

        return (new PaneRect(dropX, dropY, dropW, totalH), items);
    }

    /// <summary>
    /// Returns the non-separator popup item containing (<paramref name="x"/>, <paramref name="y"/>), or <see langword="null"/>.
    /// </summary>
    /// <param name="popupRect">Outer bounds of the popup panel.</param>
    /// <param name="items">Paired popup items belonging to the panel.</param>
    /// <param name="x">Pointer X coordinate in physical pixels.</param>
    /// <param name="y">Pointer Y coordinate in physical pixels.</param>
    public PopupItem? HitTest(PaneRect popupRect, IReadOnlyList<PopupItem> items, int x, int y)
    {
        if (!popupRect.Contains(x, y))
        {
            return null;
        }

        for (int i = 0; i < items.Count; i++)
        {
            PopupItem item = items[i];
            if (!item.Entry.IsSeparator && item.Bounds.Contains(x, y))
            {
                return item;
            }
        }

        return null;
    }

    private static int MeasurePopupWidth(IReadOnlyList<MenuItemEntry> entries, int cellWidthPx)
    {
        int maxLabelCols = 14;
        int maxShortcutCols = 0;
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].Label.Length > maxLabelCols)
            {
                maxLabelCols = entries[i].Label.Length;
            }

            int rightLen = entries[i].HasSubmenu ? 2 : entries[i].Shortcut.Length;
            if (rightLen > maxShortcutCols)
            {
                maxShortcutCols = rightLen;
            }
        }

        int totalCols = 3 + maxLabelCols + (maxShortcutCols > 0 ? 3 + maxShortcutCols : 1) + 2;
        return Math.Max(MinPopupWidthPx, totalCols * cellWidthPx);
    }

    private static int MeasurePopupHeight(IReadOnlyList<MenuItemEntry> entries, int rowHeightPx)
    {
        int totalH = VerticalPaddingPx;
        for (int i = 0; i < entries.Count; i++)
        {
            totalH += entries[i].IsSeparator ? SeparatorHeightPx : rowHeightPx;
        }

        return totalH;
    }

    private static string FormatPreviewWidthLabel(int percent) => percent switch
    {
        100 => "100%  Full Width",
        80 => "80%   Wide",
        65 => "65%   Readable",
        50 => "50%   Narrow",
        _ => $"{percent}%",
    };
}
