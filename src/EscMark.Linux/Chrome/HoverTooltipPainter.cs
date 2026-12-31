using EscMark.Linux.Graphics;
using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Layout.Regions;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Abstractions.Tables;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Finding;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Linux.Chrome;

/// <summary>
/// Paints contextual floating tooltips anchored to hovered chrome buttons, inline action pills, and Find Bar controls.
/// </summary>
internal sealed class HoverTooltipPainter
{
    /// <summary>Paints a tooltip for the currently hovered control, if any.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    public void Paint(PaintContext ctx)
    {
        if (!TryResolveTooltip(ctx, out string text, out PaneRect anchor, out bool placeBelow))
        {
            return;
        }

        int cellW = ctx.CellWidthPx;
        int cellH = ctx.CellHeightPx;
        int vpW = ctx.Layout.ViewportWidthPx;
        int vpH = ctx.Layout.ViewportHeightPx;

        const int padX = 10;
        const int padY = 5;
        int tipW = (text.Length * cellW) + (padX * 2);
        int tipH = cellH + (padY * 2);

        int tipX = Math.Clamp(anchor.X + ((anchor.Width - tipW) / 2), 8, Math.Max(8, vpW - tipW - 8));
        int tipY = placeBelow
            ? Math.Min(vpH - tipH - 8, anchor.Bottom + 6)
            : Math.Max(8, anchor.Y - tipH - 6);

        var tipRect = new PaneRect(tipX, tipY, tipW, tipH);
        ctx.Batch.Reset();
        ctx.Style.DrawPopupFrame(ctx, tipRect, drawShadow: true);
        ctx.Flush();

        ctx.Batch.Reset();
        ctx.Batch.DrawTextRun(text, tipX + padX, tipY + padY, new TextStyle(ColorSlot.ForegroundBright), ctx.Palette);
        ctx.Flush();
    }

    private static bool TryResolveTooltip(
        PaintContext ctx,
        out string text,
        out PaneRect anchor,
        out bool placeBelow)
    {
        HoverState hover = ctx.Chrome.Hover;
        if (ctx.Dialogs.Overlay is ActiveOverlay.ImageViewer viewer
            && hover.ImageViewerButton == ImageViewerButton.OpenLink
            && !string.IsNullOrWhiteSpace(viewer.LinkTarget))
        {
            ImageViewerLayout ivLayout = ctx.Dialogs.ComputeImageViewerLayout(viewer);
            if (ivLayout.HasLinkTarget)
            {
                text = FormatLinkTooltip(viewer.LinkTarget);
                anchor = ivLayout.OpenLinkButton;
                placeBelow = true;
                return true;
            }
        }

        if (hover.Button is { } btn && !string.IsNullOrEmpty(btn.Tooltip))
        {
            text = btn.Tooltip;
            anchor = btn.Bounds;
            placeBelow = false;
            return true;
        }

        if (hover.WindowButton is { } winBtn && !string.IsNullOrEmpty(winBtn.Tooltip))
        {
            text = winBtn.Tooltip;
            anchor = winBtn.Bounds;
            placeBelow = true;
            return true;
        }

        if (hover.TabCloseIndex is { } closeIdx
            && closeIdx >= 0
            && closeIdx < ctx.Document.Tabs.Count
            && ctx.Document.Tabs[closeIdx].CloseButtonBounds is { IsVisible: true } closeBounds)
        {
            text = "Close tab (Ctrl+W)";
            anchor = closeBounds;
            placeBelow = true;
            return true;
        }

        if (hover.NewTabButton && ctx.Document.NewTabButtonBounds is { IsVisible: true } newTabBounds)
        {
            text = "New untitled document (Ctrl+N)";
            anchor = newTabBounds;
            placeBelow = true;
            return true;
        }

        if (TryResolveInlineTooltip(ctx, hover, out text, out anchor))
        {
            placeBelow = false;
            return true;
        }

        if (ctx.FindBar.IsOpen && hover.FindBarControl is { } findControl)
        {
            FindBarLayout fb = ctx.FindBar.Layout;
            (string? tip, PaneRect target) = findControl switch
            {
                FindBarControl.CaseToggle => ("Match Case", fb.CaseButton),
                FindBarControl.Regex => ("Regular expression (Alt+R)", fb.RegexButton),
                FindBarControl.ReplaceToggle => ("Toggle Replace (Ctrl+H)", fb.ReplaceToggleButton),
                FindBarControl.Previous => ("Previous Match (Shift+Enter)", fb.PrevButton),
                FindBarControl.Next => ("Next Match (Enter)", fb.NextButton),
                FindBarControl.Close => ("Close (Esc)", fb.CloseButton),
                _ => (null, PaneRect.Empty),
            };
            if (tip is not null && target.IsVisible)
            {
                text = tip;
                anchor = target;
                placeBelow = true;
                return true;
            }
        }

        text = string.Empty;
        anchor = PaneRect.Empty;
        placeBelow = false;
        return false;
    }

    private static bool TryResolveInlineTooltip(PaintContext ctx, HoverState hover, out string text, out PaneRect anchor)
    {
        if (hover.ImageLinkButtonId is { } imageId)
        {
            IReadOnlyList<ImageRegion> images = ctx.Document.Layout.Images;
            for (int i = 0; i < images.Count; i++)
            {
                ImageRegion image = images[i];
                if (image.Id == imageId && !string.IsNullOrWhiteSpace(image.LinkTarget))
                {
                    if (ctx.Preview.ComputeImageLinkButtonRect(image) is { IsVisible: true } pillRect)
                    {
                        text = FormatLinkTooltip(image.LinkTarget);
                        anchor = pillRect;
                        return true;
                    }

                    break;
                }
            }
        }

        if (hover.CodeBlockCopyId is { } blockId
            && blockId.Value >= 0
            && blockId.Value < ctx.Document.Layout.CodeBlocks.Count)
        {
            CodeBlockRegion block = ctx.Document.Layout.CodeBlocks[blockId.Value];
            if (ctx.Preview.ComputeCodeBlockCopyButtonRect(block) is { IsVisible: true } copyRect)
            {
                text = ctx.Preview.IsCodeBlockCopiedFeedbackActive(blockId) ? "Copied!" : "Copy code";
                anchor = copyRect;
                return true;
            }
        }

        if (hover.EditorTableFormatButtonId is { } tableId
            && tableId.Value >= 0
            && tableId.Value < ctx.Editor.Tables.Count)
        {
            EditorTableRegion table = ctx.Editor.Tables[tableId.Value];
            if (ctx.Editor.ComputeTableFormatButtonRect(table) is { IsVisible: true } fmtRect)
            {
                text = ctx.Editor.IsTableFormattedFeedbackActive(tableId) ? "Table aligned" : "Format table (Ctrl+Alt+L)";
                anchor = fmtRect;
                return true;
            }
        }

        if (hover.DetailsSummaryId is { } detailsId)
        {
            IReadOnlyList<DetailsRegion> sections = ctx.Document.Layout.DetailsSections;
            for (int i = 0; i < sections.Count; i++)
            {
                DetailsRegion section = sections[i];
                if (section.Id == detailsId)
                {
                    PaneRect previewRect = ctx.Layout.PreviewRect;
                    int y = previewRect.Y + ctx.Layout.DocumentHeaderHeightPx + (int)((section.SummaryLineIndex * ctx.CellHeightPx) - ctx.Preview.ScrollOffsetPx);
                    text = "Toggle section";
                    anchor = new PaneRect(previewRect.X + 16, y, Math.Max(40, previewRect.Width - 32), ctx.CellHeightPx);
                    return true;
                }
            }
        }

        if (hover.DiagramToggleId is { } diagramId
            && ctx.Document.Layout.FindDiagram(diagramId) is { } diagram)
        {
            PaneRect previewRect = ctx.Layout.PreviewRect;
            int y = previewRect.Y + ctx.Layout.DocumentHeaderHeightPx + (int)((diagram.VisualLineIndex * ctx.CellHeightPx) - ctx.Preview.ScrollOffsetPx);
            text = "Toggle diagram / source";
            anchor = new PaneRect(previewRect.Right - 110, y, 96, ctx.CellHeightPx);
            return true;
        }

        if (hover.TaskCheckboxIndex is { } checkboxIdx
            && checkboxIdx >= 0
            && checkboxIdx < ctx.Document.Layout.TaskCheckboxes.Count)
        {
            TaskCheckboxRegion checkbox = ctx.Document.Layout.TaskCheckboxes[checkboxIdx];
            PaneRect previewRect = ctx.Layout.PreviewRect;
            int x = previewRect.X + 16 + (checkbox.StartColumn * ctx.CellWidthPx);
            int y = previewRect.Y + ctx.Layout.DocumentHeaderHeightPx + (int)((checkbox.VisualLineIndex * ctx.CellHeightPx) - ctx.Preview.ScrollOffsetPx);
            text = "Toggle task checkbox";
            anchor = new PaneRect(x, y, Math.Max(ctx.CellWidthPx * 3, 24), ctx.CellHeightPx);
            return true;
        }

        text = string.Empty;
        anchor = PaneRect.Empty;
        return false;
    }

    private static string FormatLinkTooltip(string target)
    {
        bool isExternalOrAnchor = target.StartsWith('#')
            || target.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || target.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        return isExternalOrAnchor
            ? $"Open {target}"
            : $"Open {target} (Ctrl+Click: new window)";
    }
}
