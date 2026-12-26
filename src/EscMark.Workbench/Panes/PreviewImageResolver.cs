using EscMark.Markdown.Abstractions.Layout;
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
}
