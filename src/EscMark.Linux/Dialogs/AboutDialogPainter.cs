using EscMark.Linux.Abstractions;
using EscMark.Linux.Graphics;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Linux.Dialogs;

/// <summary>
/// Paints the About EscMark modal dialog using <see cref="AppMetadata.Current"/>.
/// </summary>
internal sealed class AboutDialogPainter : IModalPainter
{
    private readonly ModalChromePainter _chrome;

    /// <summary>Creates an About dialog painter.</summary>
    /// <param name="chrome">Shared modal chrome helpers.</param>
    public AboutDialogPainter(ModalChromePainter chrome)
    {
        ArgumentNullException.ThrowIfNull(chrome);
        _chrome = chrome;
    }

    /// <inheritdoc />
    public bool CanPaint(ActiveOverlay overlay) => overlay is ActiveOverlay.About;

    /// <inheritdoc />
    public void Paint(PaintContext ctx, ActiveOverlay overlay)
    {
        AboutDialogLayout dlg = ctx.Dialogs.ComputeAboutLayout();
        PaneRect box = dlg.BoxRect;
        int cellW = ctx.CellWidthPx;
        int cellH = ctx.CellHeightPx;
        AppMetadata metadata = AppMetadata.Current;

        _chrome.BeginModal(ctx, box, $"About {metadata.Name}");

        int leftX = box.X + 22;
        int maxTextPx = Math.Max(cellW * 16, box.Width - 44);
        float y = box.Y + cellH + 34;

        float afterTitle = ctx.Batch.DrawTextRun(
            metadata.Name,
            leftX,
            y,
            new TextStyle(ColorSlot.AccentBlue, Flags: TextStyleFlags.Bold),
            ctx.Palette);
        ctx.Batch.DrawTextRun(
            $"  v{metadata.Version}",
            afterTitle,
            y,
            new TextStyle(ColorSlot.ForegroundMuted),
            ctx.Palette);

        y += cellH * 1.45f;
        ctx.Batch.DrawTextRun(
            TextTruncator.TruncateToWidth(metadata.Tagline, maxTextPx, cellW),
            leftX,
            y,
            new TextStyle(ColorSlot.ForegroundPrimary),
            ctx.Palette);

        y += cellH * 1.35f;
        ctx.Batch.DrawTextRun(
            TextTruncator.TruncateToWidth(metadata.Vendor, maxTextPx, cellW),
            leftX,
            y,
            new TextStyle(ColorSlot.AccentCyan, Flags: TextStyleFlags.Bold),
            ctx.Palette);

        y += cellH * 1.45f;
        ctx.Batch.AddRect(leftX, y, box.Width - 44, 1, ctx.Palette[ColorSlot.Border].WithAlpha(180));
        y += cellH * 0.7f;

        const int labelCols = 11;
        int valueX = leftX + (labelCols * cellW);
        int valueMaxPx = Math.Max(cellW * 10, box.Right - 22 - valueX);

        ReadOnlySpan<(string Key, string Value)> infoRows =
        [
            ("Runtime", metadata.Runtime),
            ("Renderer", ctx.RenderTarget.DisplayName),
            ("Platform", OperatingSystem.IsLinux() ? "Linux" : Environment.OSVersion.Platform.ToString()),
            ("License", metadata.License),
        ];

        for (int i = 0; i < infoRows.Length; i++)
        {
            (string key, string val) = infoRows[i];
            ctx.Batch.DrawTextRun(key, leftX, y, new TextStyle(ColorSlot.ForegroundMuted), ctx.Palette);
            ctx.Batch.DrawTextRun(TextTruncator.TruncateToWidth(val, valueMaxPx, cellW), valueX, y, new TextStyle(ColorSlot.ForegroundSecondary), ctx.Palette);
            y += cellH * 1.25f;
        }

        _chrome.DrawFooterDivider(ctx, box, dlg.CloseButton.Y - 14);
        _chrome.DrawButton(ctx, dlg.CopyInfoButton, "Copy Info", DialogButtonKind.Neutral, isFocused: false, isHovered: ctx.Chrome.Hover.AboutButton == AboutDialogButton.CopyInfo);
        _chrome.DrawButton(ctx, dlg.CloseButton, "Close", DialogButtonKind.Primary, isFocused: true, isHovered: ctx.Chrome.Hover.AboutButton == AboutDialogButton.Close);
        ctx.Flush();
    }
}
