using EscMark.Markdown.Abstractions.Layout;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;
using EscMark.Workbench.Layout;

namespace EscMark.Workbench.Panes;

/// <summary>
/// Caches cumulative vertical offsets, line heights, and character cell widths for scaled Preview lines.
/// </summary>
internal sealed class PreviewLineMetrics : IPreviewLineMetrics
{
    private int[] _lineTopsPx = [0];
    private int[] _lineCellWidthsPx = [];
    private int _fallbackCellWidthPx = 10;
    private int _fallbackCellHeightPx = 20;

    /// <inheritdoc />
    public int TotalHeightPx => _lineTopsPx.Length > 0 ? _lineTopsPx[^1] : 0;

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
        bool showLineNumbers)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(imageResolver);

        imageResolver.ClearCache();

        int count = layout.Lines.Count;
        int[] tops = new int[count + 1];
        int[] cellWidths = new int[count];
        int baseH = Math.Max(8, geometry.CellHeightPx);
        int baseW = Math.Max(1, geometry.CellWidthPx);
        HashSet<int>? codeHeaders = null;
        IReadOnlyList<CodeBlockRegion> codeBlocks = layout.CodeBlocks;
        if (codeBlocks.Count > 0)
        {
            codeHeaders = new HashSet<int>(codeBlocks.Count);
            for (int i = 0; i < codeBlocks.Count; i++)
            {
                codeHeaders.Add(codeBlocks[i].Frame.HeaderLineIndex);
            }
        }

        Dictionary<int, int>? imageHeights = null;
        IReadOnlyList<ImageRegion> images = layout.Images;
        if (images.Count > 0)
        {
            imageHeights = new Dictionary<int, int>(images.Count);
            for (int i = 0; i < images.Count; i++)
            {
                ImageRegion image = images[i];
                imageHeights[image.VisualLineIndex] = imageResolver.ComputeReservedHeightPx(
                    image,
                    geometry,
                    activeFilePath,
                    workspaceRoot,
                    previewWidthPercent,
                    viewMode,
                    sourceLineCount,
                    showLineNumbers);
            }
        }

        int y = 0;

        for (int i = 0; i < count; i++)
        {
            tops[i] = y;
            StyledLine line = layout.Lines[i];
            int lineH = ComputeLineHeight(line, baseH, useScaledHeadings);
            if (codeHeaders is not null && codeHeaders.Contains(i))
            {
                lineH = baseH + 4;
            }
            else if (imageHeights is not null && imageHeights.TryGetValue(i, out int imageHeightPx))
            {
                lineH = imageHeightPx;
            }

            y += lineH;
            cellWidths[i] = ComputeLineCellWidth(line, geometry, baseW, useScaledHeadings);
        }

        tops[count] = y;
        _lineTopsPx = tops;
        _lineCellWidthsPx = cellWidths;
        _fallbackCellWidthPx = baseW;
        _fallbackCellHeightPx = baseH;
    }

    /// <inheritdoc />
    public int GetLineTopY(int lineIndex)
        => lineIndex >= 0 && lineIndex < _lineTopsPx.Length ? _lineTopsPx[lineIndex] : TotalHeightPx;

    /// <inheritdoc />
    public int GetLineHeight(int lineIndex)
        => lineIndex >= 0 && lineIndex + 1 < _lineTopsPx.Length
            ? _lineTopsPx[lineIndex + 1] - _lineTopsPx[lineIndex]
            : _fallbackCellHeightPx;

    /// <inheritdoc />
    public int GetLineCellWidth(int lineIndex)
        => lineIndex >= 0 && lineIndex < _lineCellWidthsPx.Length
            ? _lineCellWidthsPx[lineIndex]
            : _fallbackCellWidthPx;

    /// <inheritdoc />
    public int FindLineAtY(int contentY)
    {
        int count = _lineTopsPx.Length - 1;
        if (count <= 0 || contentY <= 0)
        {
            return 0;
        }

        int lo = 0;
        int hi = count - 1;
        while (lo < hi)
        {
            int mid = lo + ((hi - lo) / 2);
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

    private static int ComputeLineHeight(StyledLine line, int baseH, bool useScaledHeadings)
    {
        if (!useScaledHeadings)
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

    private static int ComputeLineCellWidth(StyledLine line, WorkspaceLayout geometry, int baseW, bool useScaledHeadings)
    {
        if (!useScaledHeadings)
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
