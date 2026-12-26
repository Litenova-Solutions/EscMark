using EscMark.Linux.Abstractions;
using EscMark.Linux.Graphics;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;

namespace EscMark.Linux.Dialogs;

/// <summary>
/// Paints the scrollable keyboard and mouse reference modal dialog.
/// </summary>
internal sealed class HelpDialogPainter : IModalPainter
{
    private static readonly (string Key, string Desc)[] HelpEntries =
    [
        ("Click / Double / Triple", "Place caret, select word, select full line"),
        ("Alt + Drag (Editor)", "Rectangular box / column selection"),
        ("Ctrl+Left / Ctrl+Right", "Jump by word (+Shift to select)"),
        ("Ctrl+Backspace / Delete", "Delete word backward / forward"),
        ("Alt+Up / Alt+Down", "Move current line up or down"),
        ("Tab / Shift+Tab", "Indent / unindent selection"),
        ("Ctrl+D / Ctrl+A", "Select word / select all in focused pane"),
        ("Ctrl+C / Ctrl+X / Ctrl+V", "Copy, cut, paste (works in Editor & Preview)"),
        ("Ctrl+S / Ctrl+Z / Ctrl+Y", "Save, undo, redo"),
        ("Ctrl+Alt+L", "Format Markdown pipe tables in editor"),
        ("Ctrl+F / / / n / N", "In-document search and next / previous match"),
        ("Ctrl+P / ff", "Fuzzy file finder"),
        ("Ctrl+B / Space+e", "Toggle workspace file tree"),
        ("Space+p / Space+s", "Toggle split view / swap H-V orientation"),
        ("[ / ] / o", "Prev / next heading, link picker"),
        ("Alt+Left / Alt+Right", "Navigate back / forward in document history"),
        ("Ctrl+Click / Middle-click", "Open local Markdown link in a new window"),
        ("Ctrl++ / Ctrl+- / Ctrl+0", "Zoom font in, out, reset"),
        ("Esc / i", "Switch between Vim Normal and Insert mode"),
        (":w / :wq / :q / :q!", "Save, save+quit, quit, force quit"),
        ("a / A / r / m / d", "File tree: new file, dir, rename, move, delete"),
    ];

    private readonly ModalChromePainter _chrome;

    /// <summary>Creates a help dialog painter.</summary>
    /// <param name="chrome">Shared modal chrome helpers.</param>
    public HelpDialogPainter(ModalChromePainter chrome)
    {
        ArgumentNullException.ThrowIfNull(chrome);
        _chrome = chrome;
    }

    /// <inheritdoc />
    public bool CanPaint(ActiveOverlay overlay) => overlay is ActiveOverlay.Help;

    /// <inheritdoc />
    public void Paint(PaintContext ctx, ActiveOverlay overlay)
    {
        int vpW = ctx.Layout.ViewportWidthPx;
        int vpH = ctx.Layout.ViewportHeightPx;
        int cellW = ctx.CellWidthPx;
        int cellH = ctx.CellHeightPx;
        PaneRect box = ComputeBoxRect(vpW, vpH, cellW, cellH);

        _chrome.BeginModal(ctx, box, "Keyboard & Mouse Reference");
        ctx.Flush();

        int contentTop = box.Y + cellH + 30;
        int contentBottom = box.Bottom - 14;
        int contentHeight = Math.Max(cellH, contentBottom - contentTop);
        var clipRect = new PaneRect(box.X + 8, contentTop, Math.Max(1, box.Width - 16), contentHeight);

        using (ClipScope.Enter(ctx, clipRect))
        {
            ctx.Batch.Reset();
            DrawEntries(ctx, box, contentTop, contentBottom, contentHeight);
            ctx.Flush();
        }
    }

    private static void DrawEntries(PaintContext ctx, PaneRect box, int contentTop, int contentBottom, int contentHeight)
    {
        int cellW = ctx.CellWidthPx;
        int cellH = ctx.CellHeightPx;
        float rowStep = MathF.Round(cellH * 1.25f);
        const int keyCols = 26;
        int descMaxPx = Math.Max(cellW * 10, box.Width - 44 - (keyCols * cellW));
        int scrollPx = ctx.Dialogs.HelpScrollLine * (int)rowStep;
        float rowY = contentTop - scrollPx;

        for (int i = 0; i < HelpEntries.Length; i++)
        {
            if (rowY + cellH >= contentTop && rowY <= contentBottom)
            {
                (string key, string desc) = HelpEntries[i];
                ctx.Batch.DrawTextRun(key.PadRight(keyCols), box.X + 20, rowY, new TextStyle(ColorSlot.AccentCyan, Flags: TextStyleFlags.Bold), ctx.Palette);
                ctx.Batch.DrawTextRun(TextTruncator.TruncateToWidth(desc, descMaxPx, cellW), box.X + 20 + (keyCols * cellW), rowY, new TextStyle(ColorSlot.ForegroundSecondary), ctx.Palette);
            }

            rowY += rowStep;
        }

        ScrollbarGeometry scrollbar = ScrollbarGeometry.ComputeVertical(
            new PaneRect(box.X + 4, contentTop, box.Width - 8, contentHeight),
            scrollPx,
            HelpEntries.Length * rowStep,
            trackWidthPx: 5,
            rightInsetPx: 3);
        if (scrollbar.IsVisible)
        {
            ctx.Batch.AddRect(
                scrollbar.ThumbRect,
                ctx.Palette[ColorSlot.Border].Blend(ctx.Palette[ColorSlot.ForegroundMuted], 0.35f));
        }
    }

    private static PaneRect ComputeBoxRect(int vpW, int vpH, int cellW, int cellH)
    {
        int desiredW = (76 * cellW) + 52;
        int desiredH = (int)((HelpEntries.Length * (cellH * 1.25f)) + (cellH * 3.4f) + 28);
        int boxW = Math.Clamp(desiredW, 460, Math.Max(460, vpW - 48));
        int boxH = Math.Clamp(desiredH, 280, Math.Max(280, vpH - 48));
        return new PaneRect((vpW - boxW) / 2, (vpH - boxH) / 2, boxW, boxH);
    }
}
