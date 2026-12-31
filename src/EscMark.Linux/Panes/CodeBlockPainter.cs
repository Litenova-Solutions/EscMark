using EscMark.Linux.Graphics;
using EscMark.Linux.Typography;
using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Finding;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;

namespace EscMark.Linux.Panes;

/// <summary>
/// Paints fenced code blocks inside the preview pane with borders, language badges, horizontal scrolling, horizontal scrollbars, and copy buttons.
/// </summary>
internal sealed class CodeBlockPainter
{
    private readonly StyledLineRenderer _lineRenderer;

    /// <summary>Creates a code block painter.</summary>
    /// <param name="lineRenderer">Shared styled line renderer.</param>
    public CodeBlockPainter(StyledLineRenderer lineRenderer)
    {
        ArgumentNullException.ThrowIfNull(lineRenderer);
        _lineRenderer = lineRenderer;
    }

    /// <summary>Paints all visible fenced code blocks within <paramref name="bodyRect"/>.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="bodyRect">Scrollable preview body rectangle.</param>
    public void Paint(PaintContext ctx, PaneRect bodyRect)
    {
        IReadOnlyList<CodeBlockRegion> blocks = ctx.Document.Layout.CodeBlocks;
        if (blocks.Count == 0)
        {
            return;
        }

        IPreviewPaneView preview = ctx.Preview;
        int cellW = ctx.CellWidthPx;
        int cellH = ctx.CellHeightPx;
        int clipInset = Math.Max(1, ctx.Style.GetInnerClipInsetPx(cellW));
        var bodyClip = new PaneRect(bodyRect.X + clipInset, bodyRect.Y, Math.Max(1, bodyRect.Width - (clipInset * 2)), Math.Max(1, bodyRect.Height));

        IReadOnlyList<StyledLine> lines = ctx.Document.Layout.Lines;
        SourceRange? syncedRange = preview.SyncedSourceRange;
        SearchResultSet? searchResults = ctx.FindBar.IsActive
            ? ctx.FindBar.PreviewMatches
            : null;
        int stroke = ctx.Style.GetBorderThicknessPx(cellW);
        RgbaColor borderColor = ctx.Style.GetFrameBorderColor(ctx.Palette);

        // Binary-search the first code block whose EndLineIndex >= firstVisibleLine (O(log B) instead of O(B)).
        int padY = ctx.Layout.PanePaddingY;
        int firstVisibleLine = Math.Max(0, preview.LineMetrics.FindLineAtY(preview.ScrollOffsetPx - padY - cellH) - 1);
        int lastVisibleLine = preview.LineMetrics.FindLineAtY(preview.ScrollOffsetPx - padY + bodyRect.Height + cellH) + 1;
        int startIdx = FindFirstPotentiallyVisibleBlock(blocks, firstVisibleLine);

        for (int i = startIdx; i < blocks.Count; i++)
        {
            CodeBlockRegion block = blocks[i];
            if (block.Frame.HeaderLineIndex > lastVisibleLine)
            {
                break;
            }

            if (preview.IsLineHiddenByCollapsedDetails(block.Frame.HeaderLineIndex))
            {
                continue;
            }

            if (preview.ComputeCodeBlockBounds(block) is not { } bounds)
            {
                continue;
            }

            PaneRect boxRect = bounds.BoxRect;
            if (boxRect.Bottom < bodyRect.Y - cellH)
            {
                continue;
            }

            if (boxRect.Y > bodyRect.Bottom + cellH)
            {
                break;
            }

            using (ClipScope.Enter(ctx, bodyClip))
            {
                ctx.Batch.Reset();
                DrawBlockFrame(ctx, preview, block, boxRect, borderColor, stroke);
                ctx.Flush();
            }

            PaneRect innerClip = IntersectRect(bounds.ContentClipRect, bodyClip);
            if (innerClip.IsVisible)
            {
                PaintCodeLines(ctx, preview, block, bounds.ContentClipRect, innerClip, bodyRect, lines, syncedRange, searchResults, cellW);
            }

            using (ClipScope.Enter(ctx, bodyClip))
            {
                ctx.Batch.Reset();
                PaintHorizontalScrollbar(ctx, preview, block, bounds.HorizontalTrackRect, bounds.HorizontalThumbRect);
                PaintCopyButton(ctx, preview, block, bodyRect);
                ctx.Flush();
            }
        }
    }

    private static void DrawBlockFrame(
        PaintContext ctx,
        IPreviewPaneView preview,
        CodeBlockRegion block,
        PaneRect boxRect,
        RgbaColor borderColor,
        int stroke)
    {
        int cellW = ctx.CellWidthPx;
        int topLineY = boxRect.Y;
        RgbaColor crispBorder = ctx.Style.HeavyBoxDrawing
            ? borderColor
            : borderColor.Blend(ctx.Palette[ColorSlot.ForegroundMuted], 0.28f);

        if (!ctx.Style.HeavyBoxDrawing)
        {
            ctx.Batch.AddRect(
                boxRect.X + stroke,
                boxRect.Y + stroke,
                Math.Max(1, boxRect.Width - (stroke * 2)),
                Math.Max(1, boxRect.Height - (stroke * 2)),
                ctx.Palette[ColorSlot.Surface].WithAlpha(65));
        }

        // Left, right, and bottom crisp borders
        ctx.Batch.AddRect(boxRect.X, topLineY, stroke, boxRect.Height, crispBorder);
        ctx.Batch.AddRect(boxRect.Right - stroke, topLineY, stroke, boxRect.Height, crispBorder);
        ctx.Batch.AddRect(boxRect.X, boxRect.Bottom - stroke, boxRect.Width, stroke, crispBorder);

        // Top border broken cleanly around the calm embedded language label and the Copy button
        PaneRect? copyBtn = preview.ComputeCodeBlockCopyButtonRect(block);
        int copyGapLeft = copyBtn is { IsVisible: true } btn ? Math.Max(boxRect.X + stroke, btn.X - 6) : boxRect.Right;
        int copyGapRight = copyBtn is { IsVisible: true } btnR ? Math.Min(boxRect.Right, btnR.Right + 6) : boxRect.Right;

        int curX = boxRect.X;
        int leadW = Math.Min(Math.Max(10, cellW), Math.Max(0, copyGapLeft - curX));
        if (leadW > 0)
        {
            ctx.Batch.AddRect(curX, topLineY, leadW, stroke, crispBorder);
            curX += leadW;
        }

        if (!string.IsNullOrEmpty(block.LanguageLabel))
        {
            int smallCellW = Math.Max(1, ctx.Atlas.Fonts.GutterCellWidthPx);
            const int labelPadPx = 6;
            int maxLabelPx = copyGapLeft - curX - (labelPadPx * 2) - 4;
            if (maxLabelPx >= smallCellW * 2)
            {
                ReadOnlySpan<char> label = TextTruncator.TruncateToWidth(block.LanguageLabel, maxLabelPx, smallCellW);
                if (!label.IsEmpty)
                {
                    float labelX = curX + labelPadPx;
                    float labelY = topLineY - (ctx.CellHeightPx * 0.5f);
                    ctx.Batch.DrawSmallText(label, labelX, labelY, ctx.Palette[ColorSlot.ForegroundMuted]);
                    curX = (int)labelX + (label.Length * smallCellW) + labelPadPx;
                }
            }
        }

        if (copyGapLeft > curX)
        {
            ctx.Batch.AddRect(curX, topLineY, copyGapLeft - curX, stroke, crispBorder);
        }

        if (boxRect.Right > copyGapRight)
        {
            ctx.Batch.AddRect(copyGapRight, topLineY, boxRect.Right - copyGapRight, stroke, crispBorder);
        }
    }

    private void PaintCodeLines(
        PaintContext ctx,
        IPreviewPaneView preview,
        CodeBlockRegion block,
        PaneRect clipRect,
        PaneRect innerClip,
        PaneRect bodyRect,
        IReadOnlyList<StyledLine> lines,
        SourceRange? syncedRange,
        SearchResultSet? searchResults,
        int cellW)
    {
        using var clip = ClipScope.Enter(ctx, innerClip);
        ctx.Batch.Reset();

        int padY = ctx.Layout.PanePaddingY;
        float scrollX = preview.GetCodeBlockHorizontalScrollPx(block.Id);
        int firstCodeLine = block.Frame.HeaderLineIndex + 1;
        int lastCodeLine = Math.Min(lines.Count - 1, block.Frame.EndLineIndex - 1);

        for (int lineIdx = firstCodeLine; lineIdx <= lastCodeLine; lineIdx++)
        {
            int lineTop = preview.LineMetrics.GetLineTopY(lineIdx);
            int lineH = preview.LineMetrics.GetLineHeight(lineIdx);
            float y = bodyRect.Y + padY + lineTop - preview.ScrollOffsetPx;
            if (y > innerClip.Bottom)
            {
                break;
            }

            if (y + lineH < innerClip.Y)
            {
                continue;
            }

            StyledLine line = lines[lineIdx];
            ColumnRange? lineSel = preview.GetSelectionColumnsForLine(lineIdx);
            _lineRenderer.DrawLine(
                ctx,
                line,
                lineIdx,
                clipRect.X,
                y,
                cellW,
                lineH,
                horizontalScrollPx: scrollX,
                syncedSourceRange: syncedRange,
                selection: lineSel,
                searchResults: searchResults);
        }

        ctx.Flush();
    }

    private static void PaintHorizontalScrollbar(
        PaintContext ctx,
        IPreviewPaneView preview,
        CodeBlockRegion block,
        PaneRect hTrack,
        PaneRect hThumb)
    {
        if (!block.NeedsHorizontalScroll || !hTrack.IsVisible || !hThumb.IsVisible)
        {
            return;
        }

        bool isDraggingH = preview.DraggingCodeBlockScrollbarId == block.Id;
        bool isHoveredH = ctx.Chrome.Hover.CodeBlockScrollbarId == block.Id;

        int barH = Math.Clamp(isHoveredH || isDraggingH ? 7 : 5, 4, Math.Max(4, hTrack.Height - 2));
        int barY = hTrack.Y + ((hTrack.Height - barH) / 2);

        ctx.Batch.AddRect(hTrack.X - 2, barY - 2, hTrack.Width + 4, barH + 4, ctx.Palette[ColorSlot.Background]);
        ctx.Batch.AddRect(hTrack.X, barY, hTrack.Width, barH, ctx.Palette[ColorSlot.Surface]);

        RgbaColor thumbColor = isDraggingH
            ? ctx.Palette[ColorSlot.AccentBlue]
            : isHoveredH
                ? ctx.Palette[ColorSlot.ForegroundSecondary]
                : ctx.Palette[ColorSlot.Border].Blend(ctx.Palette[ColorSlot.ForegroundMuted], 0.55f);
        ctx.Batch.AddRect(hThumb.X, barY, hThumb.Width, barH, thumbColor);
    }

    private static void PaintCopyButton(
        PaintContext ctx,
        IPreviewPaneView preview,
        CodeBlockRegion block,
        PaneRect bodyRect)
    {
        if (preview.ComputeCodeBlockCopyButtonRect(block) is not { } btn)
        {
            return;
        }

        if (btn.Bottom < bodyRect.Y || btn.Y > bodyRect.Bottom)
        {
            return;
        }

        bool isCopied = preview.IsCodeBlockCopiedFeedbackActive(block.Id);
        bool isHovered = ctx.Chrome.Hover.CodeBlockCopyId == block.Id;
        ctx.Style.DrawButtonChrome(ctx, btn, isHovered, isCopied, isPrimary: false);

        ChromeIcon icon = isCopied ? ChromeIcon.Check : ChromeIcon.Copy;
        RgbaColor fg = isCopied
            ? ctx.Palette[ColorSlot.AccentGreen]
            : isHovered
                ? ctx.Palette[ColorSlot.ForegroundBright]
                : ctx.Palette[ColorSlot.ForegroundSecondary];
        GlyphEntry glyph = ctx.Atlas.GetIcon(icon);
        float ix = MathF.Round(btn.X + ((btn.Width - glyph.Width) * 0.5f));
        float iy = MathF.Round(btn.Y + ((btn.Height - glyph.Height) * 0.5f));
        ctx.Batch.AddGlyph(ix, iy, glyph, fg);
    }

    private static int FindFirstPotentiallyVisibleBlock(IReadOnlyList<CodeBlockRegion> blocks, int firstVisibleLine)
    {
        int lo = 0;
        int hi = blocks.Count;
        while (lo < hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            if (blocks[mid].Frame.EndLineIndex < firstVisibleLine)
            {
                lo = mid + 1;
            }
            else
            {
                hi = mid;
            }
        }

        return lo;
    }

    private static PaneRect IntersectRect(PaneRect a, PaneRect b)
    {
        int x = Math.Max(a.X, b.X);
        int y = Math.Max(a.Y, b.Y);
        int right = Math.Min(a.Right, b.Right);
        int bottom = Math.Min(a.Bottom, b.Bottom);
        return right > x && bottom > y ? new PaneRect(x, y, right - x, bottom - y) : PaneRect.Empty;
    }
}
