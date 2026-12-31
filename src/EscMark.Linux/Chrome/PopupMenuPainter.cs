using EscMark.Linux.Graphics;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Linux.Chrome;

/// <summary>
/// Paints top-menu dropdowns, cascading submenus, and the right-click Preview width popup panel.
/// </summary>
internal sealed class PopupMenuPainter
{
    /// <summary>Paints the currently open top menu dropdown and any active cascading submenu.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    public void PaintOpenDropdown(PaintContext ctx)
    {
        IChromeView chrome = ctx.Chrome;
        ChromeLayoutSnapshot snapshot = chrome.Snapshot;
        if (chrome.OpenMenuId is null || !snapshot.OpenDropdownRect.IsVisible)
        {
            return;
        }

        PaintPanel(
            ctx,
            snapshot.OpenDropdownRect,
            snapshot.DropdownItems,
            chrome.Hover.DropdownItemIndex,
            chrome.OpenSubmenuParentIndex);

        if (chrome.OpenSubmenuParentIndex is not null
            && snapshot.SubmenuItems.Count > 0
            && snapshot.OpenSubmenuRect.IsVisible)
        {
            PaintPanel(
                ctx,
                snapshot.OpenSubmenuRect,
                snapshot.SubmenuItems,
                chrome.Hover.SubmenuItemIndex,
                activeSubParent: null);
        }
    }

    /// <summary>Paints a standalone popup menu panel at <paramref name="drop"/>.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="drop">Panel bounds.</param>
    /// <param name="items">Menu items paired with their hit-test bounds.</param>
    /// <param name="hoveredIndex">Currently hovered item index, if any.</param>
    /// <param name="activeSubParent">Parent row index whose submenu is currently expanded, if any.</param>
    public void PaintPanel(
        PaintContext ctx,
        PaneRect drop,
        IReadOnlyList<PopupItem> items,
        int? hoveredIndex,
        int? activeSubParent)
    {
        ctx.Batch.Reset();
        ctx.Style.DrawPopupFrame(ctx, drop, drawShadow: true);
        ctx.Flush();

        ctx.Batch.Reset();
        int cellW = ctx.CellWidthPx;
        int cellH = ctx.CellHeightPx;

        for (int i = 0; i < items.Count; i++)
        {
            PopupItem popupItem = items[i];
            MenuItemEntry item = popupItem.Entry;
            PaneRect row = popupItem.Bounds;

            if (item.IsSeparator)
            {
                ctx.Batch.AddRect(row.X + 10, row.Y + (row.Height / 2), row.Width - 20, 1, ctx.Palette[ColorSlot.Border]);
                continue;
            }

            bool isHighlighted = hoveredIndex == popupItem.Index || activeSubParent == popupItem.Index;
            if (isHighlighted)
            {
                var highlightRect = new PaneRect(row.X + 3, row.Y, Math.Max(1, row.Width - 6), row.Height);
                RgbaColor highlightBg = ctx.Palette[ctx.Style.AccentSlots.MenuHighlightBackground];
                if (ctx.Style.HasRoundedButtons)
                {
                    ctx.Batch.AddRoundedRect(highlightRect.X, highlightRect.Y, highlightRect.Width, highlightRect.Height, CornerRadiusKind.Pill, highlightBg);
                }
                else
                {
                    ctx.Batch.AddRect(highlightRect, highlightBg);
                }
            }

            float textY = row.Y + ((row.Height - cellH) * 0.5f);
            ColorSlot labelSlot = isHighlighted ? ctx.Style.AccentSlots.MenuHighlightForeground : ColorSlot.ForegroundPrimary;
            ColorSlot rightSlot = isHighlighted ? ctx.Style.AccentSlots.MenuHighlightForeground : ColorSlot.ForegroundMuted;

            if (item.IsChecked)
            {
                ColorSlot checkSlot = isHighlighted ? ctx.Style.AccentSlots.MenuHighlightForeground : ctx.Style.AccentSlots.MenuCheck;
                ctx.Batch.DrawTextRun("*", row.X + cellW, textY, new TextStyle(checkSlot, Flags: TextStyleFlags.Bold), ctx.Palette);
            }

            ctx.Batch.DrawTextRun(
                item.Label,
                row.X + (cellW * 3),
                textY,
                new TextStyle(labelSlot, Flags: isHighlighted ? TextStyleFlags.Bold : TextStyleFlags.None),
                ctx.Palette);

            if (item.HasSubmenu)
            {
                float arrowX = row.Right - (cellW * 2);
                ctx.Batch.DrawTextRun(">", arrowX, textY, new TextStyle(rightSlot), ctx.Palette);
            }
            else if (item.Shortcut.Length > 0)
            {
                float shortcutX = row.Right - ((item.Shortcut.Length + 1) * cellW) - 2;
                ctx.Batch.DrawTextRun(item.Shortcut, shortcutX, textY, new TextStyle(rightSlot), ctx.Palette);
            }
        }

        ctx.Flush();
    }
}
