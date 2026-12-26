using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;
using EscMark.Workbench.Layout;

namespace EscMark.Workbench.Panes;

/// <summary>
/// Resolves standalone Markdown image sources, probes header dimensions, and computes aspect-preserving layout bounds.
/// </summary>
internal sealed class PreviewImageResolver
{
    private const int ImageMarginPx = 14;
    private const int PlaceholderMarginPx = 12;
    private const int BorderThicknessPx = 1;

    private readonly IFileSystem _fileSystem;
    private readonly IImageSizeReader _imageSizeReader;
    private readonly IRemoteImageStore _remoteImageStore;
    private readonly Dictionary<string, ResolvedImageSource> _sourceCache = new(StringComparer.Ordinal);

    /// <summary>Initializes a new preview image resolver.</summary>
    public PreviewImageResolver(IFileSystem fileSystem, IImageSizeReader imageSizeReader, IRemoteImageStore remoteImageStore)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentNullException.ThrowIfNull(imageSizeReader);
        ArgumentNullException.ThrowIfNull(remoteImageStore);
        _fileSystem = fileSystem;
        _imageSizeReader = imageSizeReader;
        _remoteImageStore = remoteImageStore;
    }

    /// <summary>Clears cached source resolutions and image header dimensions.</summary>
    public void ClearCache() => _sourceCache.Clear();

    /// <summary>Clears remote failure backoffs so previously failed remote images can be retried.</summary>
    public void ResetRemoteFailures() => _remoteImageStore.ResetFailures();

    /// <summary>Computes the total vertical pixel height reserved for <paramref name="image"/>.</summary>
    public int ComputeReservedHeightPx(
        ImageRegion image,
        WorkspaceLayout geometry,
        string? activeFilePath,
        string workspaceRoot,
        int previewWidthPercent,
        ViewMode viewMode,
        int sourceLineCount,
        bool showLineNumbers,
        bool isDarkTheme = true,
        bool allowRemoteImages = false)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(geometry);

        string effectiveSource = SelectSource(image, isDarkTheme);
        ResolvedImageSource resolved = Resolve(effectiveSource, activeFilePath, workspaceRoot, allowRemoteImages);
        ImageLayoutMetrics metrics = ComputeMetrics(
            image,
            resolved,
            geometry,
            previewWidthPercent,
            viewMode,
            sourceLineCount,
            showLineNumbers);
        return metrics.ReservedHeightPx;
    }

    /// <summary>Computes physical-pixel card and content bounds for <paramref name="image"/>.</summary>
    public ImageVisualBounds ComputeVisualBounds(
        ImageRegion image,
        WorkspaceLayout geometry,
        PreviewLineMetrics lineMetrics,
        float previewScrollPx,
        string? activeFilePath,
        string workspaceRoot,
        int previewWidthPercent,
        ViewMode viewMode,
        int sourceLineCount,
        bool showLineNumbers,
        bool isDarkTheme = true,
        bool allowRemoteImages = false)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(lineMetrics);

        string effectiveSource = SelectSource(image, isDarkTheme);
        ResolvedImageSource resolved = Resolve(effectiveSource, activeFilePath, workspaceRoot, allowRemoteImages);
        ImageLayoutMetrics metrics = ComputeMetrics(
            image,
            resolved,
            geometry,
            previewWidthPercent,
            viewMode,
            sourceLineCount,
            showLineNumbers);

        int cellW = Math.Max(1, geometry.CellWidthPx);
        (int contentX, int contentWidthPx) = geometry.GetPreviewContentBounds(previewWidthPercent, viewMode);
        int textStartOffsetPx = geometry.GetTextStartOffsetPx(sourceLineCount, showLineNumbers);
        int baseLeftX = contentX + textStartOffsetPx + (image.BlockquoteColumns * cellW);

        int bodyTop = geometry.PreviewRect.Y + geometry.DocumentHeaderHeightPx + geometry.PanePaddingY - (int)previewScrollPx;
        int lineY = bodyTop + lineMetrics.GetLineTopY(image.VisualLineIndex);
        bool isLogo = image.PreferredHeightPx.HasValue || image.PreferredWidthPx.HasValue;
        int border = isLogo ? 0 : BorderThicknessPx;
        int boxWidth = metrics.DrawWidthPx + (border * 2);
        int boxHeight = metrics.DrawHeightPx + (border * 2);
        int topMargin = Math.Max(0, (metrics.ReservedHeightPx - boxHeight) / 2);
        int boxTopY = lineY + topMargin;

        int boxLeftX = baseLeftX;
        if (image.Centered)
        {
            int availW = Math.Max(boxWidth, contentWidthPx - textStartOffsetPx - (image.BlockquoteColumns * cellW) - 24);
            boxLeftX = baseLeftX + Math.Max(0, (availW - boxWidth) / 2);
        }

        PaneRect boxRect = new(boxLeftX, boxTopY, boxWidth, boxHeight);
        PaneRect imageRect = new(boxLeftX + border, boxTopY + border, metrics.DrawWidthPx, metrics.DrawHeightPx);

        return new ImageVisualBounds
        {
            BoxRect = boxRect,
            ImageRect = imageRect,
            ResolvedLocalPath = resolved.ResolvedLocalPath,
            IsRemote = resolved.IsRemote,
            IsRemoteLoading = resolved.IsRemoteLoading,
            IntrinsicSize = resolved.IntrinsicSize,
        };
    }

    /// <summary>Computes the total vertical pixel height reserved for a horizontal <paramref name="strip"/>.</summary>
    public int ComputeStripReservedHeightPx(
        ImageStripRegion strip,
        WorkspaceLayout geometry,
        string? activeFilePath,
        string workspaceRoot,
        int previewWidthPercent,
        ViewMode viewMode,
        int sourceLineCount,
        bool showLineNumbers,
        bool allowRemoteImages = false)
    {
        ArgumentNullException.ThrowIfNull(strip);
        ArgumentNullException.ThrowIfNull(geometry);

        ImageStripVisualBounds layout = ComputeStripLayoutCore(
            strip,
            geometry,
            lineTopY: 0,
            activeFilePath,
            workspaceRoot,
            previewWidthPercent,
            viewMode,
            sourceLineCount,
            showLineNumbers,
            allowRemoteImages);
        return Math.Max(geometry.CellHeightPx, layout.StripRect.Height);
    }

    /// <summary>Computes physical-pixel wrapped row and item bounds for a horizontal <paramref name="strip"/>.</summary>
    public ImageStripVisualBounds ComputeStripVisualBounds(
        ImageStripRegion strip,
        WorkspaceLayout geometry,
        PreviewLineMetrics lineMetrics,
        float previewScrollPx,
        string? activeFilePath,
        string workspaceRoot,
        int previewWidthPercent,
        ViewMode viewMode,
        int sourceLineCount,
        bool showLineNumbers,
        bool allowRemoteImages = false)
    {
        ArgumentNullException.ThrowIfNull(strip);
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(lineMetrics);

        int bodyTop = geometry.PreviewRect.Y + geometry.DocumentHeaderHeightPx + geometry.PanePaddingY - (int)previewScrollPx;
        int lineY = bodyTop + lineMetrics.GetLineTopY(strip.VisualLineIndex);
        return ComputeStripLayoutCore(
            strip,
            geometry,
            lineY,
            activeFilePath,
            workspaceRoot,
            previewWidthPercent,
            viewMode,
            sourceLineCount,
            showLineNumbers,
            allowRemoteImages);
    }

    private ImageStripVisualBounds ComputeStripLayoutCore(
        ImageStripRegion strip,
        WorkspaceLayout geometry,
        int lineTopY,
        string? activeFilePath,
        string workspaceRoot,
        int previewWidthPercent,
        ViewMode viewMode,
        int sourceLineCount,
        bool showLineNumbers,
        bool allowRemoteImages)
    {
        int cellW = Math.Max(1, geometry.CellWidthPx);
        int cellH = Math.Max(8, geometry.CellHeightPx);
        (int contentX, int contentWidthPx) = geometry.GetPreviewContentBounds(previewWidthPercent, viewMode);
        int textStartOffsetPx = geometry.GetTextStartOffsetPx(sourceLineCount, showLineNumbers);
        int baseLeftX = contentX + textStartOffsetPx + (strip.BlockquoteColumns * cellW);
        int availW = Math.Max(80, contentWidthPx - textStartOffsetPx - (strip.BlockquoteColumns * cellW) - 24);
        int maxItemH = Math.Clamp(geometry.PreviewRect.Height / 2, 120, 480);
        float dpiScale = Math.Max(1.0f, cellH / 18.0f);

        int count = strip.Items.Count;
        if (count == 0)
        {
            return new ImageStripVisualBounds
            {
                StripRect = new PaneRect(baseLeftX, lineTopY, 0, cellH),
                Items = [],
            };
        }

        var measured = new MeasuredStripItem[count];
        bool anyImageReady = false;
        for (int i = 0; i < count; i++)
        {
            ImageStripItem item = strip.Items[i];
            ResolvedImageSource resolved = Resolve(item.Source, activeFilePath, workspaceRoot, allowRemoteImages);
            string label = FormatStripFallbackLabel(item);
            int w;
            int h;
            if (resolved.ResolvedLocalPath is not null && resolved.IntrinsicSize is { IsValid: true } size)
            {
                anyImageReady = true;
                float targetW = size.WidthPx * dpiScale;
                float targetH = size.HeightPx * dpiScale;
                if (item.PreferredWidthPx is > 0 && item.PreferredHeightPx is > 0)
                {
                    targetW = item.PreferredWidthPx.Value * dpiScale;
                    targetH = item.PreferredHeightPx.Value * dpiScale;
                }
                else if (item.PreferredHeightPx is > 0)
                {
                    targetH = item.PreferredHeightPx.Value * dpiScale;
                    targetW = targetH * (size.WidthPx / (float)size.HeightPx);
                }
                else if (item.PreferredWidthPx is > 0)
                {
                    targetW = item.PreferredWidthPx.Value * dpiScale;
                    targetH = targetW * (size.HeightPx / (float)size.WidthPx);
                }

                float scale = Math.Min(1.0f, Math.Min(availW / Math.Max(1f, targetW), maxItemH / Math.Max(1f, targetH)));
                w = Math.Max(16, (int)MathF.Round(targetW * scale));
                h = Math.Max(16, (int)MathF.Round(targetH * scale));
            }
            else
            {
                w = Math.Min(availW, Math.Max(cellW * 3, (label.Length + 2) * cellW));
                h = cellH;
            }

            measured[i] = new MeasuredStripItem(item, resolved, label, w, h);
        }

        int gapX = anyImageReady ? Math.Max(6, (int)MathF.Round(cellW * 0.75f)) : cellW * 2;
        int gapY = anyImageReady ? 6 : 0;
        int topPad = anyImageReady ? 3 : 0;
        int bottomPad = anyImageReady ? 3 : 0;

        var positioned = new ImageStripItemBounds[count];
        int curY = lineTopY + topPad;
        int rowStart = 0;
        while (rowStart < count)
        {
            int rowEnd = rowStart;
            int rowWidth = 0;
            int rowHeight = 0;
            while (rowEnd < count)
            {
                int nextWidth = rowEnd == rowStart
                    ? measured[rowEnd].WidthPx
                    : rowWidth + gapX + measured[rowEnd].WidthPx;
                if (rowEnd > rowStart && nextWidth > availW)
                {
                    break;
                }

                rowWidth = nextWidth;
                rowHeight = Math.Max(rowHeight, measured[rowEnd].HeightPx);
                rowEnd++;
            }

            int x = strip.Centered
                ? baseLeftX + Math.Max(0, (availW - rowWidth) / 2)
                : baseLeftX;

            for (int i = rowStart; i < rowEnd; i++)
            {
                MeasuredStripItem m = measured[i];
                int y = curY + ((rowHeight - m.HeightPx) / 2);
                positioned[i] = new ImageStripItemBounds
                {
                    Rect = new PaneRect(x, y, m.WidthPx, m.HeightPx),
                    DisplayLabel = m.Label,
                    LinkTarget = m.Item.LinkTarget,
                    Source = m.Item.Source,
                    ResolvedLocalPath = m.Resolved.ResolvedLocalPath,
                    IsRemote = m.Resolved.IsRemote,
                    IsRemoteLoading = m.Resolved.IsRemoteLoading,
                    IntrinsicSize = m.Resolved.IntrinsicSize,
                };
                x += m.WidthPx + gapX;
            }

            curY += rowHeight;
            if (rowEnd < count)
            {
                curY += gapY;
            }

            rowStart = rowEnd;
        }

        int totalHeight = Math.Max(cellH, (curY - lineTopY) + bottomPad);
        return new ImageStripVisualBounds
        {
            StripRect = new PaneRect(baseLeftX, lineTopY, availW, totalHeight),
            Items = positioned,
        };
    }

    private static string FormatStripFallbackLabel(ImageStripItem item)
    {
        if (!string.IsNullOrWhiteSpace(item.AltText))
        {
            return item.AltText.Trim();
        }

        if (!string.IsNullOrWhiteSpace(item.LinkTarget))
        {
            return item.LinkTarget.Trim();
        }

        return item.Source.Trim();
    }

    private ResolvedImageSource Resolve(string source, string? activeFilePath, string workspaceRoot, bool allowRemoteImages)
    {
        string baseDir = !string.IsNullOrWhiteSpace(activeFilePath)
            ? Path.GetDirectoryName(activeFilePath) ?? workspaceRoot
            : workspaceRoot;
        string cacheKey = $"{baseDir}\0{(allowRemoteImages ? '1' : '0')}\0{source}";
        if (_sourceCache.TryGetValue(cacheKey, out ResolvedImageSource cached))
        {
            return cached;
        }

        ResolvedImageSource resolved = ResolveUncached(source, baseDir, allowRemoteImages);
        if (!resolved.IsRemoteLoading)
        {
            _sourceCache[cacheKey] = resolved;
        }

        return resolved;
    }

    private ResolvedImageSource ResolveUncached(string source, string baseDir, bool allowRemoteImages)
    {
        if (string.IsNullOrWhiteSpace(source))
        {
            return new ResolvedImageSource(null, false, false, null);
        }

        string trimmed = source.Trim();
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri))
        {
            if (uri.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase)
                || uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase))
            {
                RemoteImageResolution remote = _remoteImageStore.Resolve(trimmed, allowRemoteImages);
                if (remote.Status == RemoteImageFetchStatus.Ready
                    && !string.IsNullOrWhiteSpace(remote.CachedLocalPath)
                    && _fileSystem.FileExists(remote.CachedLocalPath))
                {
                    ImageDimensions? dims = _imageSizeReader.TryReadSize(remote.CachedLocalPath);
                    if (dims is not { IsValid: true })
                    {
                        dims = null;
                    }

                    return new ResolvedImageSource(remote.CachedLocalPath, IsRemote: true, IsRemoteLoading: false, dims);
                }

                return new ResolvedImageSource(
                    null,
                    IsRemote: true,
                    IsRemoteLoading: remote.Status == RemoteImageFetchStatus.Loading,
                    null);
            }

            if (uri.Scheme.Equals("file", StringComparison.OrdinalIgnoreCase))
            {
                string? localPath = TryGetLocalFilePath(uri);
                if (localPath is not null)
                {
                    return ProbeLocalPath(localPath, baseDir);
                }

                return new ResolvedImageSource(null, false, false, null);
            }
        }

        string unescaped = TryUnescape(trimmed);
        ResolvedImageSource result = ProbeLocalPath(unescaped, baseDir);
        if (result.ResolvedLocalPath is null && !string.Equals(unescaped, trimmed, StringComparison.Ordinal))
        {
            return ProbeLocalPath(trimmed, baseDir);
        }

        return result;
    }

    private ResolvedImageSource ProbeLocalPath(string candidate, string baseDir)
    {
        string? fullPath = TryResolveFullPath(candidate, baseDir);
        if (fullPath is null || !_fileSystem.FileExists(fullPath))
        {
            return new ResolvedImageSource(null, false, false, null);
        }

        ImageDimensions? dimensions = _imageSizeReader.TryReadSize(fullPath);
        if (dimensions is not { IsValid: true })
        {
            dimensions = null;
        }

        return new ResolvedImageSource(fullPath, false, false, dimensions);
    }

    private static ImageLayoutMetrics ComputeMetrics(
        ImageRegion image,
        ResolvedImageSource resolved,
        WorkspaceLayout geometry,
        int previewWidthPercent,
        ViewMode viewMode,
        int sourceLineCount,
        bool showLineNumbers)
    {
        int cellW = Math.Max(1, geometry.CellWidthPx);
        int cellH = Math.Max(8, geometry.CellHeightPx);
        (_, int contentWidthPx) = geometry.GetPreviewContentBounds(previewWidthPercent, viewMode);
        int textStartOffsetPx = geometry.GetTextStartOffsetPx(sourceLineCount, showLineNumbers);

        int maxW = Math.Max(80, contentWidthPx - textStartOffsetPx - (image.BlockquoteColumns * cellW) - 24);
        int maxH = Math.Clamp((int)(geometry.PreviewRect.Height * 0.65f), 260, 720);

        if (resolved.IntrinsicSize is { IsValid: true } size)
        {
            float targetW = size.WidthPx;
            float targetH = size.HeightPx;
            float dpiScale = Math.Max(1.0f, cellH / 18.0f);
            if (image.PreferredWidthPx is > 0 && image.PreferredHeightPx is > 0)
            {
                targetW = image.PreferredWidthPx.Value * dpiScale;
                targetH = image.PreferredHeightPx.Value * dpiScale;
            }
            else if (image.PreferredHeightPx is > 0)
            {
                targetH = image.PreferredHeightPx.Value * dpiScale;
                targetW = targetH * (size.WidthPx / (float)size.HeightPx);
            }
            else if (image.PreferredWidthPx is > 0)
            {
                targetW = image.PreferredWidthPx.Value * dpiScale;
                targetH = targetW * (size.HeightPx / (float)size.WidthPx);
            }

            float scale = Math.Min(1.0f, Math.Min(maxW / targetW, maxH / targetH));
            int drawW = Math.Max(16, (int)MathF.Round(targetW * scale));
            int drawH = Math.Max(16, (int)MathF.Round(targetH * scale));
            return new ImageLayoutMetrics(drawW, drawH, drawH + ImageMarginPx);
        }

        int placeholderW = Math.Min(maxW, Math.Max(cellW * 32, 320));
        int placeholderH = Math.Max((cellH * 2) + 12, 48);
        return new ImageLayoutMetrics(placeholderW, placeholderH, placeholderH + PlaceholderMarginPx);
    }

    private static string SelectSource(ImageRegion image, bool isDarkTheme)
        => isDarkTheme
            ? (image.DarkSource ?? image.Source)
            : (image.LightSource ?? image.Source);

    private static string? TryGetLocalFilePath(Uri uri)
    {
        try
        {
            return TryUnescape(uri.LocalPath);
        }
        catch (UriFormatException)
        {
            return null;
        }
    }

    private static string TryUnescape(string value)
    {
        try
        {
            return Uri.UnescapeDataString(value);
        }
        catch (UriFormatException)
        {
            return value;
        }
    }

    private static string? TryResolveFullPath(string path, string baseDir)
    {
        try
        {
            return Path.IsPathRooted(path)
                ? Path.GetFullPath(path)
                : Path.GetFullPath(Path.Combine(baseDir, path));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    private readonly record struct ResolvedImageSource(
        string? ResolvedLocalPath,
        bool IsRemote,
        bool IsRemoteLoading,
        ImageDimensions? IntrinsicSize);

    private readonly record struct ImageLayoutMetrics(
        int DrawWidthPx,
        int DrawHeightPx,
        int ReservedHeightPx);

    private readonly record struct MeasuredStripItem(
        ImageStripItem Item,
        ResolvedImageSource Resolved,
        string Label,
        int WidthPx,
        int HeightPx);
}
