using EscMark.Linux.Abstractions;
using EscMark.Linux.Graphics;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Linux.Dialogs;

/// <summary>
/// Paints the unsaved changes confirmation modal dialog.
/// </summary>
internal sealed class UnsavedChangesDialogPainter : IModalPainter
{
    private readonly ModalChromePainter _chrome;

    /// <summary>Creates an unsaved changes dialog painter.</summary>
    /// <param name="chrome">Shared modal chrome helpers.</param>
    public UnsavedChangesDialogPainter(ModalChromePainter chrome)
    {
        ArgumentNullException.ThrowIfNull(chrome);
        _chrome = chrome;
    }

    /// <inheritdoc />
    public bool CanPaint(ActiveOverlay overlay) => overlay is ActiveOverlay.UnsavedChanges;

    /// <inheritdoc />
    public void Paint(PaintContext ctx, ActiveOverlay overlay)
    {
        if (overlay is not ActiveOverlay.UnsavedChanges dialog)
        {
            return;
        }

        UnsavedDialogLayout dlg = ctx.Dialogs.ComputeUnsavedLayout();
        PaneRect box = dlg.BoxRect;
        int cellW = ctx.CellWidthPx;
        int cellH = ctx.CellHeightPx;

        _chrome.BeginModal(ctx, box, "Unsaved Changes");

        string docName = string.IsNullOrWhiteSpace(dialog.DocumentName) ? "this document" : dialog.DocumentName;
        string question = dialog.PendingAction switch
        {
            PendingUnsavedAction.OpenFile open => $"Save changes to \"{docName}\" before opening \"{open.TargetFile.FileName}\"?",
            _ => $"Save changes to \"{docName}\" before closing?",
        };

        int maxTextPx = Math.Max(cellW * 16, box.Width - 40);
        float msgY = box.Y + cellH + 36;
        ctx.Batch.DrawTextRun(
            TextTruncator.TruncateToWidth(question, maxTextPx, cellW),
            box.X + 20,
            msgY,
            new TextStyle(ColorSlot.ForegroundBright),
            ctx.Palette);

        ctx.Batch.DrawTextRun(
            TextTruncator.TruncateToWidth("Your changes will be lost if you don't save them.", maxTextPx, cellW),
            box.X + 20,
            msgY + (cellH * 1.45f),
            new TextStyle(ColorSlot.ForegroundMuted),
            ctx.Palette);

        _chrome.DrawFooterDivider(ctx, box, dlg.SaveButton.Y - 14);
        _chrome.DrawButton(ctx, dlg.DontSaveButton, "Don't Save", DialogButtonKind.Destructive, dialog.FocusedChoice == UnsavedChangesChoice.DontSave, ctx.Chrome.Hover.UnsavedChoice == UnsavedChangesChoice.DontSave);
        _chrome.DrawButton(ctx, dlg.CancelButton, "Cancel", DialogButtonKind.Neutral, dialog.FocusedChoice == UnsavedChangesChoice.Cancel, ctx.Chrome.Hover.UnsavedChoice == UnsavedChangesChoice.Cancel);
        _chrome.DrawButton(ctx, dlg.SaveButton, "Save", DialogButtonKind.Primary, dialog.FocusedChoice == UnsavedChangesChoice.Save, ctx.Chrome.Hover.UnsavedChoice == UnsavedChangesChoice.Save);
        ctx.Flush();
    }
}
