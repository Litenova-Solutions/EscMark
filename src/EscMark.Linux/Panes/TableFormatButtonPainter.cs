using EscMark.Linux.Graphics;
using EscMark.Linux.Typography;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Abstractions.Tables;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Linux.Panes;

/// <summary>
/// Paints inline Format / Aligned action pills over hovered or recently aligned Markdown pipe tables in the editor.
/// </summary>
internal sealed class TableFormatButtonPainter
{
    /// <summary>Paints visible inline table format buttons inside <paramref name="bodyRect"/>.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="bodyRect">Scrollable editor body rectangle.</param>
    public void Paint(PaintContext ctx, PaneRect bodyRect)
    {
        IEditorPaneView editor = ctx.Editor;
        IReadOnlyList<EditorTableRegion> tables = editor.Tables;
        if (tables.Count == 0)
        {
            return;
        }

        int inset = ctx.Style.GetInnerClipInsetPx(ctx.CellWidthPx);
        var clipRect = new PaneRect(bodyRect.X + inset, bodyRect.Y, Math.Max(1, bodyRect.Width - (inset * 2)), Math.Max(1, bodyRect.Height));
        using var clip = ClipScope.Enter(ctx, clipRect);
        ctx.Batch.Reset();

        for (int i = 0; i < tables.Count; i++)
        {
            EditorTableRegion table = tables[i];
            if (table.IsCodeFence)
            {
                continue;
            }

            bool isFormatted = editor.IsTableFormattedFeedbackActive(table.Id);
            bool isHoveredTable = editor.HoveredTableId == table.Id && table.NeedsFormatting;
            if (!isFormatted && !isHoveredTable)
            {
                continue;
            }

            if (editor.ComputeTableFormatButtonRect(table) is not { } btn)
            {
                continue;
            }

            if (btn.Bottom < bodyRect.Y || btn.Y > bodyRect.Bottom)
            {
                continue;
            }

            bool isBtnHovered = editor.IsTableFormatButtonHovered && isHoveredTable;
            ctx.Style.DrawButtonChrome(ctx, btn, isBtnHovered, isFormatted, isPrimary: false);

            ChromeIcon icon = isFormatted ? ChromeIcon.Check : ChromeIcon.TableFormat;
            ColorSlot fgSlot = isFormatted
                ? ColorSlot.AccentGreen
                : isBtnHovered
                    ? ColorSlot.SelectionForeground
                    : ColorSlot.ForegroundBright;
            GlyphEntry glyph = ctx.Atlas.GetIcon(icon);
            float ix = MathF.Round(btn.X + 7);
            float iy = MathF.Round(btn.Y + ((btn.Height - glyph.Height) * 0.5f));
            ctx.Batch.AddGlyph(ix, iy, glyph, ctx.Palette[fgSlot]);

            string label = isFormatted ? "Aligned" : "Format";
            float textY = btn.Y + ((btn.Height - ctx.CellHeightPx) * 0.5f);
            ctx.Batch.DrawTextRun(
                label,
                ix + glyph.Width + 5,
                textY,
                new TextStyle(fgSlot, Flags: isFormatted || isBtnHovered ? TextStyleFlags.Bold : TextStyleFlags.None),
                ctx.Palette);
        }

        ctx.Flush();
    }
}
