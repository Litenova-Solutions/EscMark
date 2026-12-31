using EscMark.Linux.Abstractions;
using EscMark.Linux.Graphics;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Linux.Dialogs;

/// <summary>
/// Paints filterable list modals for both Find File and Open Link overlays.
/// </summary>
internal sealed class FilterListDialogPainter : IModalPainter
{
    private readonly ModalChromePainter _chrome;

    /// <summary>Creates a filter list dialog painter.</summary>
    /// <param name="chrome">Shared modal chrome helpers.</param>
    public FilterListDialogPainter(ModalChromePainter chrome)
    {
        ArgumentNullException.ThrowIfNull(chrome);
        _chrome = chrome;
    }

    /// <inheritdoc />
    public bool CanPaint(ActiveOverlay overlay)
        => overlay is ActiveOverlay.FileFinder or ActiveOverlay.LinkPicker;

    /// <inheritdoc />
    public void Paint(PaintContext ctx, ActiveOverlay overlay)
    {
        PaneRect box = ModalChromePainter.ComputeDefaultModalRect(
            ctx.Layout.ViewportWidthPx,
            ctx.Layout.ViewportHeightPx);

        switch (overlay)
        {
            case ActiveOverlay.FileFinder finder:
                PaintList(
                    ctx,
                    box,
                    "Find File",
                    finder.Query,
                    finder.SelectedIndex,
                    finder.Matches.Count,
                    i => ctx.Workspace.GetRelativePath(finder.Matches[i]),
                    null);
                break;

            case ActiveOverlay.LinkPicker picker:
                PaintList(
                    ctx,
                    box,
                    "Open Link",
                    picker.Query,
                    picker.SelectedIndex,
                    picker.Matches.Count,
                    i => picker.Matches[i].DisplayText,
                    i => picker.Matches[i].Url);
                break;
        }
    }

    private void PaintList(
        PaintContext ctx,
        PaneRect box,
        string title,
        string query,
        int selectedIndex,
        int itemCount,
        Func<int, string> primaryText,
        Func<int, string>? secondaryText)
    {
        int cellW = ctx.CellWidthPx;
        int cellH = ctx.CellHeightPx;

        _chrome.BeginModal(ctx, box, title);

        int inputY = (int)(box.Y + (cellH * 2.3f));
        _chrome.DrawInputBox(ctx, new PaneRect(box.X + 16, inputY - 4, box.Width - 32, cellH + 8));

        string displayQuery = query.Length > 0 ? $"{query}|" : "Type to filter...";
        ColorSlot queryColor = query.Length > 0 ? ColorSlot.ForegroundBright : ColorSlot.ForegroundMuted;
        ctx.Batch.DrawTextRun(displayQuery, box.X + 24, inputY, new TextStyle(queryColor), ctx.Palette);

        float listTop = inputY + cellH + 16;
        int maxRows = Math.Max(1, (int)((box.Bottom - listTop - 16) / cellH));
        int scrollOffset = Math.Max(0, selectedIndex - maxRows + 1);

        if (itemCount == 0)
        {
            ctx.Batch.DrawTextRun("No matching entries.", box.X + 24, listTop, new TextStyle(ColorSlot.ForegroundMuted), ctx.Palette);
            ctx.Flush();
            return;
        }

        for (int row = 0; row < maxRows && scrollOffset + row < itemCount; row++)
        {
            int idx = scrollOffset + row;
            float rowY = listTop + (row * cellH);
            bool selected = idx == selectedIndex;

            if (selected)
            {
                var rowRect = new PaneRect(box.X + 16, (int)rowY, box.Width - 32, cellH);
                RgbaColor rowBg = ctx.Palette[ctx.Style.AccentSlots.FocusedRowBackground];
                if (ctx.Style.HasRoundedButtons)
                {
                    ctx.Batch.AddRoundedRect(rowRect.X, rowRect.Y, rowRect.Width, rowRect.Height, CornerRadiusKind.Pill, rowBg);
                }
                else
                {
                    ctx.Batch.AddRect(rowRect, rowBg);
                }
            }

            string text = primaryText(idx);
            if (secondaryText is not null)
            {
                text = $"{text}  ({secondaryText(idx)})";
            }

            ColorSlot fg = selected ? ctx.Style.AccentSlots.FocusedRowForeground : ColorSlot.ForegroundPrimary;
            TextStyleFlags flags = selected ? TextStyleFlags.Bold : TextStyleFlags.None;
            ctx.Batch.DrawTextRun(TextTruncator.TruncateToWidth(text, box.Width - 48, cellW), box.X + 24, rowY, new TextStyle(fg, Flags: flags), ctx.Palette);
        }

        ctx.Flush();
    }
}
