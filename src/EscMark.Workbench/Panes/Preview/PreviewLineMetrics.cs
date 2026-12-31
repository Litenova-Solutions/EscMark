using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Layout.Regions;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;
using EscMark.Workbench.Layout;

namespace EscMark.Workbench.Panes.Preview;

/// <summary>
/// Caches cumulative vertical offsets, line heights, hidden state, and character cell widths for scaled Preview lines
/// with reusable backing buffers and zero-allocation sorted region merging.
/// </summary>
internal sealed class PreviewLineMetrics : IPreviewLineMetrics
{
    private const int DiagramHeaderReservePx = 32;
    private const int DiagramBottomPaddingPx = 12;
    private const int DiagramMarginPx = 14;

    private int[] _lineTopsPx = [0];
    private int[] _lineCellWidthsPx = [];
    private bool[] _lineHidden = [];
    private int _lineCount;
    private int _fallbackCellWidthPx = 10;
    private int _fallbackCellHeightPx = 20;

    /// <inheritdoc />
    public int TotalHeightPx => _lineTopsPx[_lineCount];

    /// <summary>Returns whether <paramref name="lineIndex"/> is hidden inside a collapsed details section.</summary>
    public bool IsLineHidden(int lineIndex)
        => (uint)lineIndex < (uint)_lineCount && _lineHidden[lineIndex];

    /// <summary>Rebuilds cached line vertical offsets, hidden masks, and character cell widths for the supplied layout.</summary>
    public void Rebuild(
        DocumentLayout layout,
        WorkspaceLayout geometry,
        bool useScaledHeadings,
        PreviewImageResolver imageResolver,
        string? activeFilePath,
        string workspaceRoot,
        int previewWidthPercent,
        ViewMode viewMode,
        int sourceLineCount,
        bool showLineNumbers,
        bool isDarkTheme = true,
        bool allowRemoteImages = false,
        IReadOnlySet<DetailsSectionId>? collapsedDetails = null,
        IReadOnlyDictionary<DiagramId, (int WidthPx, int HeightPx)>? diagramSizes = null,
        IReadOnlySet<DiagramId>? sourceDiagramIds = null)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(imageResolver);

        imageResolver.ClearCache();

        ReadOnlySpan<StyledLine> lineSpan = layout.LineSpan;
        int count = lineSpan.Length > 0 ? lineSpan.Length : layout.Lines.Count;
        bool useSpan = lineSpan.Length == count;

        if (_lineTopsPx.Length < count + 1)
        {
            _lineTopsPx = new int[Math.Max(count + 1, _lineTopsPx.Length * 2)];
        }

        if (_lineCellWidthsPx.Length < count)
        {
            _lineCellWidthsPx = new int[Math.Max(count, Math.Max(64, _lineCellWidthsPx.Length * 2))];
        }

        if (_lineHidden.Length < count)
        {
            _lineHidden = new bool[Math.Max(count, Math.Max(64, _lineHidden.Length * 2))];
        }

        Array.Clear(_lineHidden, 0, count);
        MarkCollapsedDetailsLines(layout.DetailsSections, collapsedDetails, count, _lineHidden);

        int[] tops = _lineTopsPx;
        int[] cellWidths = _lineCellWidthsPx;
        bool[] hidden = _lineHidden;
        int baseH = Math.Max(8, geometry.CellHeightPx);
        int baseW = Math.Max(1, geometry.CellWidthPx);

        IReadOnlyList<CodeBlockRegion> codeBlocks = layout.CodeBlocks;
        int codeBlockCount = codeBlocks.Count;
        int codeIdx = 0;
        int nextCodeHeader = codeBlockCount > 0 ? codeBlocks[0].Frame.HeaderLineIndex : -1;

        IReadOnlyList<ImageRegion> images = layout.Images;
        int imageCount = images.Count;
        int imgIdx = 0;
        int nextImgLine = imageCount > 0 ? images[0].VisualLineIndex : -1;

        IReadOnlyList<ImageStripRegion> strips = layout.ImageStrips;
        int stripCount = strips.Count;
        int stripIdx = 0;
        int nextStripLine = stripCount > 0 ? strips[0].VisualLineIndex : -1;

        IReadOnlyList<DiagramRegion> diagrams = layout.Diagrams;
        int diagramCount = diagrams.Count;
        int diagIdx = 0;
        int nextDiagLine = diagramCount > 0 ? diagrams[0].VisualLineIndex : -1;

        IReadOnlyList<InlineImageRegion> inlineImages = layout.InlineImages;
        int inlineCount = inlineImages.Count;
        int inlineIdx = 0;
        int nextInlineLine = inlineCount > 0 ? inlineImages[0].VisualLineIndex : -1;

        int y = 0;
        for (int i = 0; i < count; i++)
        {
            tops[i] = y;
            StyledLine line = useSpan ? lineSpan[i] : layout.Lines[i];
            cellWidths[i] = ComputeLineCellWidth(in line, geometry, baseW, useScaledHeadings);

            while (codeIdx < codeBlockCount && nextCodeHeader < i)
            {
                codeIdx++;
                nextCodeHeader = codeIdx < codeBlockCount ? codeBlocks[codeIdx].Frame.HeaderLineIndex : -1;
            }

            while (imgIdx < imageCount && nextImgLine < i)
            {
                imgIdx++;
                nextImgLine = imgIdx < imageCount ? images[imgIdx].VisualLineIndex : -1;
            }

            while (stripIdx < stripCount && nextStripLine < i)
            {
                stripIdx++;
                nextStripLine = stripIdx < stripCount ? strips[stripIdx].VisualLineIndex : -1;
            }

            while (diagIdx < diagramCount && nextDiagLine < i)
            {
                diagIdx++;
                nextDiagLine = diagIdx < diagramCount ? diagrams[diagIdx].VisualLineIndex : -1;
            }

            while (inlineIdx < inlineCount && nextInlineLine < i)
            {
                inlineIdx++;
                nextInlineLine = inlineIdx < inlineCount ? inlineImages[inlineIdx].VisualLineIndex : -1;
            }

            if (hidden[i])
            {
                continue;
            }

            int lineH = ComputeLineHeight(in line, baseH, useScaledHeadings);

            if (i == nextCodeHeader)
            {
                lineH = baseH + 4;
                codeIdx++;
                nextCodeHeader = codeIdx < codeBlockCount ? codeBlocks[codeIdx].Frame.HeaderLineIndex : -1;
            }
            else if (i == nextImgLine)
            {
                lineH = imageResolver.ComputeReservedHeightPx(
                    images[imgIdx],
                    geometry,
                    activeFilePath,
                    workspaceRoot,
                    previewWidthPercent,
                    viewMode,
                    sourceLineCount,
                    showLineNumbers,
                    isDarkTheme,
                    allowRemoteImages);
                imgIdx++;
                nextImgLine = imgIdx < imageCount ? images[imgIdx].VisualLineIndex : -1;
            }
            else if (i == nextStripLine)
            {
                lineH = imageResolver.ComputeStripReservedHeightPx(
                    strips[stripIdx],
                    geometry,
                    activeFilePath,
                    workspaceRoot,
                    previewWidthPercent,
                    viewMode,
                    sourceLineCount,
                    showLineNumbers,
                    allowRemoteImages,
                    isDarkTheme);
                stripIdx++;
                nextStripLine = stripIdx < stripCount ? strips[stripIdx].VisualLineIndex : -1;
            }
            else if (i == nextDiagLine)
            {
                lineH = ComputeDiagramReservedHeightPx(
                    diagrams[diagIdx],
                    geometry,
                    baseH,
                    baseW,
                    previewWidthPercent,
                    viewMode,
                    sourceLineCount,
                    showLineNumbers,
                    diagramSizes,
                    sourceDiagramIds);
                diagIdx++;
                nextDiagLine = diagIdx < diagramCount ? diagrams[diagIdx].VisualLineIndex : -1;
            }

            if (i == nextInlineLine)
            {
                int maxInlineH = 0;
                while (inlineIdx < inlineCount && inlineImages[inlineIdx].VisualLineIndex == i)
                {
                    int h = imageResolver.ComputeInlineImageReservedHeightPx(
                        inlineImages[inlineIdx],
                        geometry,
                        activeFilePath,
                        workspaceRoot,
                        previewWidthPercent,
                        viewMode,
                        sourceLineCount,
                        showLineNumbers,
                        isDarkTheme,
                        allowRemoteImages);
                    if (h > maxInlineH)
                    {
                        maxInlineH = h;
                    }

                    inlineIdx++;
                }

                nextInlineLine = inlineIdx < inlineCount ? inlineImages[inlineIdx].VisualLineIndex : -1;
                if (maxInlineH > baseH)
                {
                    lineH = Math.Max(lineH, maxInlineH + 4);
                }
            }

            y += lineH;
        }

        tops[count] = y;
        _lineCount = count;
        _fallbackCellWidthPx = baseW;
        _fallbackCellHeightPx = baseH;
    }

    /// <inheritdoc />
    public int GetLineTopY(int lineIndex)
        => (uint)lineIndex <= (uint)_lineCount ? _lineTopsPx[lineIndex] : TotalHeightPx;

    /// <inheritdoc />
    public int GetLineHeight(int lineIndex)
        => (uint)lineIndex < (uint)_lineCount
            ? _lineTopsPx[lineIndex + 1] - _lineTopsPx[lineIndex]
            : _fallbackCellHeightPx;

    /// <inheritdoc />
    public int GetLineCellWidth(int lineIndex)
        => (uint)lineIndex < (uint)_lineCount
            ? _lineCellWidthsPx[lineIndex]
            : _fallbackCellWidthPx;

    /// <inheritdoc />
    public int FindLineAtY(int contentY)
    {
        int count = _lineCount;
        if (count <= 0 || contentY <= 0)
        {
            return 0;
        }

        int lo = 0;
        int hi = count - 1;
        while (lo < hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            if (_lineTopsPx[mid + 1] <= contentY)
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

    private static void MarkCollapsedDetailsLines(
        IReadOnlyList<DetailsRegion> sections,
        IReadOnlySet<DetailsSectionId>? collapsedDetails,
        int lineCount,
        bool[] hidden)
    {
        if (collapsedDetails is null || collapsedDetails.Count == 0 || sections.Count == 0)
        {
            return;
        }

        for (int s = 0; s < sections.Count; s++)
        {
            DetailsRegion section = sections[s];
            if (!collapsedDetails.Contains(section.Id))
            {
                continue;
            }

            int start = Math.Clamp(section.BodyStartLineIndex, 0, lineCount);
            int end = Math.Clamp(section.BodyEndLineIndexExclusive, start, lineCount);
            for (int line = start; line < end; line++)
            {
                hidden[line] = true;
            }
        }
    }

    private static int ComputeDiagramReservedHeightPx(
        DiagramRegion diagram,
        WorkspaceLayout geometry,
        int baseH,
        int baseW,
        int previewWidthPercent,
        ViewMode viewMode,
        int sourceLineCount,
        bool showLineNumbers,
        IReadOnlyDictionary<DiagramId, (int WidthPx, int HeightPx)>? diagramSizes,
        IReadOnlySet<DiagramId>? sourceDiagramIds)
    {
        if (sourceDiagramIds is not null && sourceDiagramIds.Contains(diagram.Id))
        {
            return (Math.Max(1, diagram.FallbackLines.Length) + 2) * baseH;
        }

        if (diagramSizes is not null && diagramSizes.TryGetValue(diagram.Id, out (int WidthPx, int HeightPx) size) && size.WidthPx > 0 && size.HeightPx > 0)
        {
            (_, int contentWidthPx) = geometry.GetPreviewContentBounds(previewWidthPercent, viewMode);
            int textStartOffsetPx = geometry.GetTextStartOffsetPx(sourceLineCount, showLineNumbers);
            int boxW = Math.Max(120, contentWidthPx - textStartOffsetPx - (diagram.BlockquoteColumns * baseW) - 24);
            int maxW = Math.Max(48, boxW - 16);
            float scale = size.WidthPx > maxW ? maxW / (float)size.WidthPx : 1.0f;
            int scaledH = Math.Max(48, (int)MathF.Round(size.HeightPx * scale));
            return scaledH + DiagramHeaderReservePx + DiagramBottomPaddingPx + DiagramMarginPx;
        }

        return Math.Max(220, baseH * 10);
    }

    private static int ComputeLineHeight(in StyledLine line, int baseH, bool useScaledHeadings)
    {
        if (!useScaledHeadings || line.HeadingLevel == 0)
        {
            return baseH;
        }

        return line.HeadingLevel switch
        {
            1 => (int)MathF.Round(baseH * 1.72f) + (line.HasBottomRule ? 8 : 0),
            2 => (int)MathF.Round(baseH * 1.44f) + (line.HasBottomRule ? 6 : 0),
            3 => (int)MathF.Round(baseH * 1.22f),
            _ => baseH,
        };
    }

    private static int ComputeLineCellWidth(in StyledLine line, WorkspaceLayout geometry, int baseW, bool useScaledHeadings)
    {
        if (!useScaledHeadings || line.HeadingLevel == 0)
        {
            return baseW;
        }

        return line.HeadingLevel switch
        {
            1 => geometry.Heading1CellWidthPx,
            2 => geometry.Heading2CellWidthPx,
            3 => geometry.Heading3CellWidthPx,
            _ => baseW,
        };
    }
}
