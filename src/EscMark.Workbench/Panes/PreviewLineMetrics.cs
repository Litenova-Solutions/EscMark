using EscMark.Markdown.Abstractions.Layout;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;
using EscMark.Workbench.Layout;

namespace EscMark.Workbench.Panes;

/// <summary>
/// Caches cumulative vertical offsets, line heights, and character cell widths for scaled Preview lines
/// with reusable backing buffers and zero-allocation sorted region merging.
/// </summary>
internal sealed class PreviewLineMetrics : IPreviewLineMetrics
{
    private int[] _lineTopsPx = [0];
    private int[] _lineCellWidthsPx = [];
    private int _lineCount;
    private int _fallbackCellWidthPx = 10;
    private int _fallbackCellHeightPx = 20;

    /// <inheritdoc />
    public int TotalHeightPx => _lineTopsPx[_lineCount];

    /// <summary>Rebuilds cached line vertical offsets and character cell widths for the supplied layout.</summary>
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
        bool allowRemoteImages = false)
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

        int[] tops = _lineTopsPx;
        int[] cellWidths = _lineCellWidthsPx;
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

        int y = 0;
        for (int i = 0; i < count; i++)
        {
            tops[i] = y;
            StyledLine line = useSpan ? lineSpan[i] : layout.Lines[i];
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
                    allowRemoteImages);
                stripIdx++;
                nextStripLine = stripIdx < stripCount ? strips[stripIdx].VisualLineIndex : -1;
            }

            y += lineH;
            cellWidths[i] = ComputeLineCellWidth(in line, geometry, baseW, useScaledHeadings);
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
