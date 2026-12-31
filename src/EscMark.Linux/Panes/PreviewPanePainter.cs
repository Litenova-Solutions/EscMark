using EscMark.Linux.Abstractions;
using EscMark.Linux.Graphics;
using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Layout.Regions;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Finding;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;

namespace EscMark.Linux.Panes;

/// <summary>
/// Paints the rendered Markdown preview pane including callouts, scaled headings, rules, selections, search highlights, scrollbars, code blocks, images, and diagrams.
/// </summary>
internal sealed class PreviewPanePainter : IPanePainter
{
    private const string OpenChevronText = "\u25BE ";
    private const string ClosedChevronText = "\u25B8 ";

    private readonly StyledLineRenderer _lineRenderer;
    private readonly WelcomeScreenPainter _welcomePainter;
    private readonly CodeBlockPainter _codeBlockPainter;
    private readonly ImageBlockPainter _imageBlockPainter;
    private readonly DiagramBlockPainter _diagramBlockPainter;
    private readonly CalloutPainter _calloutPainter;

    /// <summary>Creates a preview pane painter.</summary>
    /// <param name="lineRenderer">Shared styled line renderer.</param>
    /// <param name="welcomePainter">Start Page painter shown when no document is open.</param>
    /// <param name="codeBlockPainter">Fenced code block painter.</param>
    /// <param name="imageBlockPainter">Standalone, strip, and inline image painter.</param>
    /// <param name="diagramBlockPainter">Mermaid and display math SVG diagram painter.</param>
    /// <param name="calloutPainter">GitHub-style alert callout backdrop painter.</param>
    public PreviewPanePainter(
        StyledLineRenderer lineRenderer,
        WelcomeScreenPainter welcomePainter,
        CodeBlockPainter codeBlockPainter,
        ImageBlockPainter imageBlockPainter,
        DiagramBlockPainter diagramBlockPainter,
        CalloutPainter calloutPainter)
    {
        ArgumentNullException.ThrowIfNull(lineRenderer);
        ArgumentNullException.ThrowIfNull(welcomePainter);
        ArgumentNullException.ThrowIfNull(codeBlockPainter);
        ArgumentNullException.ThrowIfNull(imageBlockPainter);
        ArgumentNullException.ThrowIfNull(diagramBlockPainter);
        ArgumentNullException.ThrowIfNull(calloutPainter);
        _lineRenderer = lineRenderer;
        _welcomePainter = welcomePainter;
        _codeBlockPainter = codeBlockPainter;
        _imageBlockPainter = imageBlockPainter;
        _diagramBlockPainter = diagramBlockPainter;
        _calloutPainter = calloutPainter;
    }

    /// <inheritdoc />
    public void Paint(PaintContext ctx, PaneRect rect)
    {
        int inset = ctx.Style.GetInnerClipInsetPx(ctx.CellWidthPx);
        var innerRect = new PaneRect(rect.X + inset, rect.Y + inset, Math.Max(1, rect.Width - (inset * 2)), Math.Max(1, rect.Height - (inset * 2)));

        if (!ctx.Document.HasOpenDocument)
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
            _calloutPainter.Paint(ctx, bodyRect, bodyTop);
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
        _diagramBlockPainter.Paint(ctx, codeBodyRect);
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
        IReadOnlyList<DetailsRegion> detailsSections = ctx.Document.Layout.DetailsSections;
        IReadOnlyList<TaskCheckboxRegion> taskCheckboxes = ctx.Document.Layout.TaskCheckboxes;
        IPreviewLineMetrics metrics = preview.LineMetrics;
        float previewScrollPx = preview.ScrollOffsetPx;
        int firstLine = Math.Max(0, metrics.FindLineAtY((int)(previewScrollPx - padY)) - 1);

        int detailsCursor = FindFirstDetailsAtOrAfter(detailsSections, firstLine);
        int checkboxCursor = FindFirstCheckboxAtOrAfter(taskCheckboxes, firstLine);
        DetailsSectionId? hoveredDetailsId = ctx.Chrome.Hover.DetailsSummaryId;
        int? hoveredCheckboxIndex = ctx.Chrome.Hover.TaskCheckboxIndex;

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
        TextStyle chevronStyle = new(ColorSlot.AccentBlue, Flags: TextStyleFlags.Bold | TextStyleFlags.NonSelectable);

        for (int lineIdx = firstLine; lineIdx < lines.Count; lineIdx++)
        {
            int lineTop = metrics.GetLineTopY(lineIdx);
            int lineH = metrics.GetLineHeight(lineIdx);
            if (lineH <= 0 || preview.IsLineHiddenByCollapsedDetails(lineIdx))
            {
                continue;
            }

            float y = bodyTop + padY + lineTop - previewScrollPx;
            if (y > rect.Bottom)
            {
                break;
            }

            if (y + lineH < bodyTop)
            {
                continue;
            }

            while (detailsCursor < detailsSections.Count && detailsSections[detailsCursor].SummaryLineIndex < lineIdx)
            {
                detailsCursor++;
            }

            DetailsRegion? summarySection = detailsCursor < detailsSections.Count && detailsSections[detailsCursor].SummaryLineIndex == lineIdx
                ? detailsSections[detailsCursor]
                : null;

            while (checkboxCursor < taskCheckboxes.Count && taskCheckboxes[checkboxCursor].VisualLineIndex < lineIdx)
            {
                checkboxCursor++;
            }

            StyledLine line = lines[lineIdx];
            byte scaledHeading = useScaledHeadings && line.HeadingLevel is 1 or 2 or 3 ? line.HeadingLevel : (byte)0;
            int lineCellW = metrics.GetLineCellWidth(lineIdx);
            int textBoxH = line.HasBottomRule && scaledHeading is 1 or 2 ? Math.Max(cellH, lineH - 7) : lineH;

            if (summarySection is { } section && hoveredDetailsId == section.Id)
            {
                int hoverW = Math.Max(1, ruleRightEdge - textStartX + 6);
                ctx.Batch.AddRect(textStartX - 4, y, hoverW, textBoxH, ctx.Palette[ColorSlot.Surface].WithAlpha(90));
            }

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

            if (summarySection is { } activeSummary)
            {
                PaintDetailsChevronOverride(ctx, line, activeSummary, preview.IsDetailsExpanded(activeSummary.Id), textStartX, y, lineCellW, textBoxH, chevronStyle, hoveredDetailsId == activeSummary.Id);
            }

            if (hoveredCheckboxIndex is { } hoverCb)
            {
                int scan = checkboxCursor;
                while (scan < taskCheckboxes.Count && taskCheckboxes[scan].VisualLineIndex == lineIdx)
                {
                    if (scan == hoverCb)
                    {
                        TaskCheckboxRegion cb = taskCheckboxes[scan];
                        float cbX = textStartX + (cb.StartColumn * lineCellW) - 2f;
                        float cbW = Math.Max(lineCellW, (cb.EndColumnExclusive - cb.StartColumn) * lineCellW) + 4f;
                        ctx.Batch.AddRect(cbX, y, cbW, textBoxH, ctx.Palette[ColorSlot.AccentBlue].WithAlpha(48));
                    }

                    scan++;
                }
            }

            if (useScaledHeadings && line.HasBottomRule && scaledHeading is 1 or 2 && ruleRightEdge > textStartX)
            {
                ctx.Batch.AddRect(textStartX, y + lineH - 3f, ruleRightEdge - textStartX, 1f, ctx.Palette[ColorSlot.Border].WithAlpha(190));
            }
        }
    }

    private static void PaintDetailsChevronOverride(
        PaintContext ctx,
        StyledLine line,
        DetailsRegion section,
        bool isExpanded,
        int textStartX,
        float y,
        int lineCellW,
        int textBoxH,
        TextStyle chevronStyle,
        bool isHovered)
    {
        ReadOnlySpan<StyledSpan> spans = line.Spans.Span;
        if (spans.Length == 0)
        {
            return;
        }

        string desiredChevron = isExpanded ? OpenChevronText : ClosedChevronText;
        ReadOnlySpan<char> firstText = spans[0].TextSpan;
        if (firstText.Equals(desiredChevron.AsSpan(), StringComparison.Ordinal))
        {
            return;
        }

        if (!firstText.Equals(OpenChevronText.AsSpan(), StringComparison.Ordinal)
            && !firstText.Equals(ClosedChevronText.AsSpan(), StringComparison.Ordinal))
        {
            return;
        }

        RgbaColor patchColor = isHovered
            ? ctx.Palette[ColorSlot.Background].Blend(ctx.Palette[ColorSlot.Surface], 0.35f)
            : ctx.Palette[ColorSlot.Background];
        ctx.Batch.AddRect(textStartX, y, lineCellW * 2, textBoxH, patchColor);
        ctx.Batch.DrawTextRun(desiredChevron, textStartX, y, chevronStyle, ctx.Palette);
    }

    private static int FindFirstDetailsAtOrAfter(IReadOnlyList<DetailsRegion> sections, int lineIndex)
    {
        int lo = 0;
        int hi = sections.Count;
        while (lo < hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            if (sections[mid].SummaryLineIndex < lineIndex)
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

    private static int FindFirstCheckboxAtOrAfter(IReadOnlyList<TaskCheckboxRegion> checkboxes, int lineIndex)
    {
        int lo = 0;
        int hi = checkboxes.Count;
        while (lo < hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            if (checkboxes[mid].VisualLineIndex < lineIndex)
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
