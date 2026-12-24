using EscMark.Linux.Abstractions;
using EscMark.Linux.Graphics;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Workspace;

namespace EscMark.Linux.Dialogs;

/// <summary>
/// Paints file-action prompt and confirmation dialogs (New, Rename, Move, Delete).
/// </summary>
internal sealed class FileActionDialogPainter : IModalPainter
{
    private readonly ModalChromePainter _chrome;

    /// <summary>Creates a file-action dialog painter.</summary>
    /// <param name="chrome">Shared modal chrome helpers.</param>
    public FileActionDialogPainter(ModalChromePainter chrome)
    {
        ArgumentNullException.ThrowIfNull(chrome);
        _chrome = chrome;
    }

    /// <inheritdoc />
    public bool CanPaint(ActiveOverlay overlay) => overlay is ActiveOverlay.FileAction;

    /// <inheritdoc />
    public void Paint(PaintContext ctx, ActiveOverlay overlay)
    {
        if (overlay is not ActiveOverlay.FileAction action)
        {
            return;
        }

        PaneRect box = ModalChromePainter.ComputeDefaultModalRect(
            ctx.Layout.ViewportWidthPx,
            ctx.Layout.ViewportHeightPx);
        int cellH = ctx.CellHeightPx;

        _chrome.BeginModal(ctx, box, action.Title);
        ctx.Batch.DrawTextRun(action.Prompt, box.X + 20, box.Y + (cellH * 2.5f), new TextStyle(ColorSlot.ForegroundSecondary), ctx.Palette);

        if (action.Operation != FileOperationKind.Delete)
        {
            int inputY = (int)(box.Y + (cellH * 4.2f));
            _chrome.DrawInputBox(ctx, new PaneRect(box.X + 20, inputY - 4, box.Width - 40, cellH + 8));
            ctx.Batch.DrawTextRun($"{action.InputText}|", box.X + 28, inputY, new TextStyle(ColorSlot.ForegroundBright), ctx.Palette);
        }

        ctx.Batch.DrawTextRun("Enter: confirm    Esc: cancel", box.X + 20, box.Y + (cellH * 6.5f), new TextStyle(ColorSlot.ForegroundMuted), ctx.Palette);
        ctx.Flush();
    }
}
