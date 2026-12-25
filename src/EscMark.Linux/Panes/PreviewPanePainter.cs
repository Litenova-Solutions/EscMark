using EscMark.Linux.Abstractions;
using EscMark.Linux.Graphics;
using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Finding;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;

namespace EscMark.Linux.Panes;

/// <summary>
/// Paints the rendered Markdown preview pane including scaled headings, rules, selections, search highlights, scrollbars, and code blocks.
/// </summary>
internal sealed class PreviewPanePainter : IPanePainter
{
    private readonly StyledLineRenderer _lineRenderer;
    private readonly WelcomeScreenPainter _welcomePainter;
    private readonly CodeBlockPainter _codeBlockPainter;
    private readonly ImageBlockPainter _imageBlockPainter;

    /// <summary>Creates a preview pane painter.</summary>
    /// <param name="lineRenderer">Shared styled line renderer.</param>
    /// <param name="welcomePainter">Welcome screen painter shown when no file is open.</param>
    /// <param name="codeBlockPainter">Fenced code block painter.</param>
    /// <param name="imageBlockPainter">Standalone image and placeholder card painter.</param>
    public PreviewPanePainter(
        StyledLineRenderer lineRenderer,
        WelcomeScreenPainter welcomePainter,
        CodeBlockPainter codeBlockPainter,
        ImageBlockPainter imageBlockPainter)
    {
        ArgumentNullException.ThrowIfNull(lineRenderer);
        ArgumentNullException.ThrowIfNull(welcomePainter);
        ArgumentNullException.ThrowIfNull(codeBlockPainter);
        ArgumentNullException.ThrowIfNull(imageBlockPainter);
        _lineRenderer = lineRenderer;
        _welcomePainter = welcomePainter;
        _codeBlockPainter = codeBlockPainter;
        _imageBlockPainter = imageBlockPainter;
    }

    /// <inheritdoc />
    public void Paint(PaintContext ctx, PaneRect rect)
    {
        int inset = ctx.Style.GetInnerClipInsetPx(ctx.CellWidthPx);
        var innerRect = new PaneRect(rect.X + inset, rect.Y + inset, Math.Max(1, rect.Width - (inset * 2)), Math.Max(1, rect.Height - (inset * 2)));

        if (ctx.Document.ActiveFile is null)
        {
            _welcomePainter.Paint(ctx, innerRect);
            return;
        }

        int headerH = ctx.Layout.DocumentHeaderHeightPx;
        int bodyTop = rect.Y + headerH;
        int bodyHeight = Math.Max(1, rect.Height - headerH - inset);

        if (headerH > 0)
        {
            using (ClipScope.Enter(ctx, innerRect))
            {
                ctx.Batch.Reset();
                ctx.Style.DrawPaneHeader(ctx, rect, headerH, TextTruncator.FormatDocumentTitle(ctx.Document), "Preview", ctx.Chrome.Focus == PaneFocus.Preview);
                ctx.Flush();
            }
        }

        var bodyRect = new PaneRect(rect.X + Math.Max(1, inset), bodyTop, Math.Max(1, rect.Width - (Math.Max(1, inset) * 2)), bodyHeight);
        using (ClipScope.Enter(ctx, bodyRect))
        {
            ctx.Batch.Reset();
            PaintBodyLines(ctx, rect, bodyTop, bodyHeight);
            if (ctx.Preview.ComputeScrollbarGeometry() is { } scrollbar)
            {
                ctx.Style.DrawScrollbar(
                    ctx,
                    scrollbar,
                    ctx.Chrome.Hover.Scrollbar == PaneFocus.Preview,
                    ctx.Preview.IsScrollbarDragging);
            }

            ctx.Flush();
        }

        var codeBodyRect = new PaneRect(rect.X, bodyTop, rect.Width, bodyHeight);
        _codeBlockPainter.Paint(ctx, codeBodyRect);
        _imageBlockPainter.Paint(ctx, codeBodyRect);
    }

    private void PaintBodyLines(PaintContext ctx, PaneRect rect, int bodyTop, int bodyHeight)
    {
        IPreviewPaneView preview = ctx.Preview;
        IWorkspaceLayoutView layout = ctx.Layout;
        int cellW = ctx.CellWidthPx;
        int cellH = ctx.CellHeightPx;
        int padY = layout.PanePaddingY;
        int contentX = layout.PreviewContentOriginX;
        int contentW = layout.PreviewContentWidthPx;
        int sourceLines = ctx.Editor.Buffer?.LineCount ?? 0;
        bool showLineNumbers = ctx.Appearance.ShowLineNumbers;
        int gutterDividerX = showLineNumbers
            ? contentX + layout.GetGutterDividerOffsetPx(sourceLines)
            : contentX;
        int textStartX = contentX + layout.PreviewTextStartOffsetPx;

        if (showLineNumbers)
        {
            ctx.Batch.AddRect(gutterDividerX, bodyTop + 2, 1, Math.Max(1, bodyHeight - 4), ctx.Palette[ColorSlot.Border].WithAlpha(135));
        }

        IReadOnlyList<StyledLine> lines = ctx.Document.Layout.Lines;
        IPreviewLineMetrics metrics = preview.LineMetrics;
        float previewScrollPx = preview.ScrollOffsetPx;
        int firstLine = Math.Max(0, metrics.FindLineAtY((int)(previewScrollPx - padY)) - 1);

        SourceRange? syncedRange = preview.SyncedSourceRange;
        SearchResultSet? searchResults = ctx.FindBar.IsActive
            ? ctx.FindBar.PreviewMatches
            : null;
        RgbaColor gutterColor = ctx.Palette[ColorSlot.GutterText];
        bool useScaledHeadings = ctx.Appearance.UseScaledHeadings;
        int syncBarX = showLineNumbers ? gutterDividerX + 2 : contentX + 4;
        int ruleRightEdge = Math.Min(
            contentX + contentW - Math.Max(16, cellW * 2),
            rect.Right - layout.ScrollbarTrackWidthPx - layout.ScrollbarRightInsetPx - 8);

        for (int lineIdx = firstLine; lineIdx < lines.Count; lineIdx++)
        {
            int lineTop = metrics.GetLineTopY(lineIdx);
            int lineH = metrics.GetLineHeight(lineIdx);
            float y = bodyTop + padY + lineTop - previewScrollPx;
            if (y > rect.Bottom)
            {
                break;
            }

            if (y + lineH < bodyTop)
            {
                continue;
            }

            StyledLine line = lines[lineIdx];
            byte scaledHeading = useScaledHeadings && line.HeadingLevel is 1 or 2 or 3 ? line.HeadingLevel : (byte)0;
            int lineCellW = metrics.GetLineCellWidth(lineIdx);
            int textBoxH = line.HasBottomRule && scaledHeading is 1 or 2 ? Math.Max(cellH, lineH - 7) : lineH;

            if (showLineNumbers && line.SourceLineNumber is { } srcLine && srcLine > 0)
            {
                float gutterY = y + Math.Max(0f, (textBoxH - cellH) * 0.5f);
                ctx.Batch.DrawGutterNumber(srcLine, gutterDividerX - 8, gutterY, gutterColor);
            }

            if (line.CodeBlockId is { } blockId)
            {
                PaintCodeBlockQuotePrefix(ctx, lines, blockId.Value, textStartX, y);
                continue;
            }

            ColumnRange? lineSel = preview.GetSelectionColumnsForLine(lineIdx);
            _lineRenderer.DrawLine(
                ctx,
                line,
                lineIdx,
                textStartX,
                y,
                lineCellW,
                textBoxH,
                horizontalScrollPx: 0f,
                scaledHeadingLevel: scaledHeading,
                syncedSourceRange: syncedRange,
                selection: lineSel,
                searchResults: searchResults,
                hoveredLinkUrl: ctx.Chrome.Hover.LinkUrl,
                syncAccentBarX: syncBarX);

            if (useScaledHeadings && line.HasBottomRule && scaledHeading is 1 or 2 && ruleRightEdge > textStartX)
            {
                ctx.Batch.AddRect(textStartX, y + lineH - 3f, ruleRightEdge - textStartX, 1f, ctx.Palette[ColorSlot.Border].WithAlpha(190));
            }
        }
    }

    private static void PaintCodeBlockQuotePrefix(
        PaintContext ctx,
        IReadOnlyList<StyledLine> lines,
        int codeBlockId,
        int textStartX,
        float y)
    {
        IReadOnlyList<CodeBlockRegion> blocks = ctx.Document.Layout.CodeBlocks;
        if (codeBlockId < 0 || codeBlockId >= blocks.Count)
        {
            return;
        }

        StyledLine headerLine = lines[blocks[codeBlockId].Frame.HeaderLineIndex];
        float bqX = textStartX;
        ReadOnlySpan<StyledSpan> spans = headerLine.Spans.Span;
        for (int i = 0; i < spans.Length; i++)
        {
            StyledSpan span = spans[i];
            bqX = ctx.Batch.DrawTextRun(span.TextSpan, bqX, y, span.Style, ctx.Palette);
        }
    }
}
