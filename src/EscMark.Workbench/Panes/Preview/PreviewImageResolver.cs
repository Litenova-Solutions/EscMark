using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Layout.Regions;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Parsing.Extensions;
using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;
using EscMark.Workbench.Layout;

namespace EscMark.Workbench.Panes.Preview;

/// <summary>
/// Resolves standalone, strip, and inline Markdown image sources, probes header dimensions, and computes aspect-preserving layout bounds.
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

        if (IsHiddenForTheme(image.ThemeVisibility, isDarkTheme))
        {
            return 0;
        }

        string effectiveSource = SelectSource(image.Source, image.DarkSource, image.LightSource, isDarkTheme);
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

        bool hidden = IsHiddenForTheme(image.ThemeVisibility, isDarkTheme);
        string effectiveSource = SelectSource(image.Source, image.DarkSource, image.LightSource, isDarkTheme);
        if (hidden)
        {
            return new ImageVisualBounds
            {
                BoxRect = PaneRect.Empty,
                ImageRect = PaneRect.Empty,
                IsHiddenByTheme = true,
            };
        }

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
        bool isLogo = image.PreferredHeightPx.HasValue || image.PreferredWidthPx.HasValue || image.WidthPercent.HasValue;
        int border = isLogo ? 0 : BorderThicknessPx;
        int boxWidth = metrics.DrawWidthPx + (border * 2);
        int boxHeight = metrics.DrawHeightPx + (border * 2);
        int topMargin = Math.Max(0, (metrics.ReservedHeightPx - boxHeight) / 2);
        int boxTopY = lineY + topMargin;

        int boxLeftX = baseLeftX;
        if (image.Centered || image.Alignment == TextAlignment.Center)
        {
            int availW = Math.Max(boxWidth, contentWidthPx - textStartOffsetPx - (image.BlockquoteColumns * cellW) - 24);
            boxLeftX = baseLeftX + Math.Max(0, (availW - boxWidth) / 2);
        }
        else if (image.Alignment == TextAlignment.Right)
        {
            int availW = Math.Max(boxWidth, contentWidthPx - textStartOffsetPx - (image.BlockquoteColumns * cellW) - 24);
            boxLeftX = baseLeftX + Math.Max(0, availW - boxWidth);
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
            FailureReason = resolved.FailureReason,
            IsHiddenByTheme = false,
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
        bool allowRemoteImages = false,
        bool isDarkTheme = true)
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
            allowRemoteImages,
            isDarkTheme);
        return layout.StripRect.Height;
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
        bool allowRemoteImages = false,
        bool isDarkTheme = true)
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
            allowRemoteImages,
            isDarkTheme);
    }

    /// <summary>Computes the desired physical pixel height of an inline image for line-height reservation.</summary>
    public int ComputeInlineImageReservedHeightPx(
        InlineImageRegion inlineImage,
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
        ArgumentNullException.ThrowIfNull(inlineImage);
        ArgumentNullException.ThrowIfNull(geometry);

        if (IsHiddenForTheme(inlineImage.ThemeVisibility, isDarkTheme))
        {
            return 0;
        }

        string effectiveSource = SelectSource(inlineImage.Source, inlineImage.DarkSource, inlineImage.LightSource, isDarkTheme);
        ResolvedImageSource resolved = Resolve(effectiveSource, activeFilePath, workspaceRoot, allowRemoteImages);
        (_, int drawH) = ComputeInlineDrawSize(inlineImage, resolved, geometry, previewWidthPercent, viewMode, sourceLineCount, showLineNumbers);
        return drawH;
    }

    /// <summary>Computes physical-pixel bounding rectangle and resolved media state for an <paramref name="inlineImage"/> span.</summary>
    public InlineImageVisualBounds ComputeInlineImageBounds(
        InlineImageRegion inlineImage,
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
        ArgumentNullException.ThrowIfNull(inlineImage);
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(lineMetrics);

        bool hidden = IsHiddenForTheme(inlineImage.ThemeVisibility, isDarkTheme);
        string effectiveSource = SelectSource(inlineImage.Source, inlineImage.DarkSource, inlineImage.LightSource, isDarkTheme);
        if (hidden)
        {
            return new InlineImageVisualBounds
            {
                Rect = PaneRect.Empty,
                Source = effectiveSource,
                AltText = inlineImage.AltText,
                LinkTarget = inlineImage.LinkTarget,
                IsHiddenByTheme = true,
            };
        }

        ResolvedImageSource resolved = Resolve(effectiveSource, activeFilePath, workspaceRoot, allowRemoteImages);
        (int drawW, int drawH) = ComputeInlineDrawSize(inlineImage, resolved, geometry, previewWidthPercent, viewMode, sourceLineCount, showLineNumbers);

        (int contentX, _) = geometry.GetPreviewContentBounds(previewWidthPercent, viewMode);
        int textStartX = contentX + geometry.GetTextStartOffsetPx(sourceLineCount, showLineNumbers);
        int lineCellW = Math.Max(1, lineMetrics.GetLineCellWidth(inlineImage.VisualLineIndex));
        int lineH = Math.Max(1, lineMetrics.GetLineHeight(inlineImage.VisualLineIndex));
        int bodyTop = geometry.PreviewRect.Y + geometry.DocumentHeaderHeightPx + geometry.PanePaddingY - (int)previewScrollPx;
        int lineTopY = bodyTop + lineMetrics.GetLineTopY(inlineImage.VisualLineIndex);

        int x = textStartX + (inlineImage.StartColumn * lineCellW);
        int y = lineTopY + Math.Max(0, (lineH - drawH) / 2);

        return new InlineImageVisualBounds
        {
            Rect = new PaneRect(x, y, drawW, drawH),
            Source = effectiveSource,
            AltText = inlineImage.AltText,
            LinkTarget = inlineImage.LinkTarget,
            ResolvedLocalPath = resolved.ResolvedLocalPath,
            IsRemote = resolved.IsRemote,
            IsRemoteLoading = resolved.IsRemoteLoading,
            FailureReason = resolved.FailureReason,
            IsHiddenByTheme = false,
            IntrinsicSize = resolved.IntrinsicSize,
        };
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
        bool allowRemoteImages,
        bool isDarkTheme)
    {
        int cellW = Math.Max(1, geometry.CellWidthPx);
        int cellH = Math.Max(8, geometry.CellHeightPx);
        (int contentX, int contentWidthPx) = geometry.GetPreviewContentBounds(previewWidthPercent, viewMode);
        int textStartOffsetPx = geometry.GetTextStartOffsetPx(sourceLineCount, showLineNumbers);
        int baseLeftX = contentX + textStartOffsetPx + (strip.BlockquoteColumns * cellW);
        int availW = Math.Max(80, contentWidthPx - textStartOffsetPx - (strip.BlockquoteColumns * cellW) - 24);
        int maxItemH = Math.Max(2400, availW * 4);
        float dpiScale = geometry.DpiScale;

        int count = strip.Items.Count;
        if (count == 0)
        {
            return new ImageStripVisualBounds
            {
                StripRect = new PaneRect(baseLeftX, lineTopY, 0, cellH),
                Items = [],
            };
        }

        int gapX = Math.Max(4, (int)MathF.Round(4f * dpiScale));
        int gapY = Math.Max(4, (int)MathF.Round(4f * dpiScale));

        var measured = new MeasuredStripItem[count];
        bool anyImageReady = false;
        bool anyVisible = false;
        for (int i = 0; i < count; i++)
        {
            ImageStripItem item = strip.Items[i];
            bool hidden = IsHiddenForTheme(item.ThemeVisibility, isDarkTheme);
            string effectiveSource = SelectSource(item.Source, item.DarkSource, item.LightSource, isDarkTheme);
            string label = FormatStripFallbackLabel(item);

            if (hidden)
            {
                measured[i] = new MeasuredStripItem(item, effectiveSource, default, label, 0, 0, IsHidden: true);
                continue;
            }

            anyVisible = true;
            ResolvedImageSource resolved = Resolve(effectiveSource, activeFilePath, workspaceRoot, allowRemoteImages);
            int itemMaxW = item.WidthPercent is > 0 and <= 100
                ? Math.Max(24, (int)MathF.Round((availW - gapX) * (item.WidthPercent.Value / 100f)))
                : availW;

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
                else if (item.WidthPercent is > 0 and <= 100)
                {
                    targetW = itemMaxW;
                    targetH = targetW * (size.HeightPx / (float)size.WidthPx);
                }

                float scale = Math.Min(1.0f, Math.Min(itemMaxW / Math.Max(1f, targetW), maxItemH / Math.Max(1f, targetH)));
                w = Math.Max(12, (int)MathF.Round(targetW * scale));
                h = Math.Max(12, (int)MathF.Round(targetH * scale));
            }
            else
            {
                w = Math.Min(itemMaxW, Math.Max(cellW * 3, (label.Length + 2) * cellW));
                h = cellH;
            }

            measured[i] = new MeasuredStripItem(item, effectiveSource, resolved, label, w, h, IsHidden: false);
        }

        if (!anyVisible)
        {
            var hiddenItems = new ImageStripItemBounds[count];
            for (int i = 0; i < count; i++)
            {
                hiddenItems[i] = new ImageStripItemBounds
                {
                    Rect = PaneRect.Empty,
                    DisplayLabel = measured[i].Label,
                    LinkTarget = measured[i].Item.LinkTarget,
                    Source = measured[i].EffectiveSource,
                    IsHiddenByTheme = true,
                };
            }

            return new ImageStripVisualBounds
            {
                StripRect = PaneRect.Empty,
                Items = hiddenItems,
            };
        }

        int effectiveGapX = anyImageReady ? gapX : cellW * 2;
        int effectiveGapY = anyImageReady ? gapY : 0;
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
            int visibleInRow = 0;
            while (rowEnd < count)
            {
                if (measured[rowEnd].IsHidden)
                {
                    rowEnd++;
                    continue;
                }

                int nextWidth = visibleInRow == 0
                    ? measured[rowEnd].WidthPx
                    : rowWidth + effectiveGapX + measured[rowEnd].WidthPx;
                if (visibleInRow > 0 && nextWidth > availW)
                {
                    break;
                }

                rowWidth = nextWidth;
                rowHeight = Math.Max(rowHeight, measured[rowEnd].HeightPx);
                visibleInRow++;
                rowEnd++;
            }

            int x = strip.Centered
                ? baseLeftX + Math.Max(0, (availW - rowWidth) / 2)
                : baseLeftX;

            for (int i = rowStart; i < rowEnd; i++)
            {
                MeasuredStripItem m = measured[i];
                if (m.IsHidden)
                {
                    positioned[i] = new ImageStripItemBounds
                    {
                        Rect = PaneRect.Empty,
                        DisplayLabel = m.Label,
                        LinkTarget = m.Item.LinkTarget,
                        Source = m.EffectiveSource,
                        IsHiddenByTheme = true,
                    };
                    continue;
                }

                int y = curY + ((rowHeight - m.HeightPx) / 2);
                positioned[i] = new ImageStripItemBounds
                {
                    Rect = new PaneRect(x, y, m.WidthPx, m.HeightPx),
                    DisplayLabel = m.Label,
                    LinkTarget = m.Item.LinkTarget,
                    Source = m.EffectiveSource,
                    ResolvedLocalPath = m.Resolved.ResolvedLocalPath,
                    IsRemote = m.Resolved.IsRemote,
                    IsRemoteLoading = m.Resolved.IsRemoteLoading,
                    FailureReason = m.Resolved.FailureReason,
                    IsHiddenByTheme = false,
                    IntrinsicSize = m.Resolved.IntrinsicSize,
                };
                x += m.WidthPx + effectiveGapX;
            }

            if (visibleInRow > 0)
            {
                curY += rowHeight;
                if (rowEnd < count)
                {
                    curY += effectiveGapY;
                }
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

    private static (int DrawW, int DrawH) ComputeInlineDrawSize(
        InlineImageRegion inlineImage,
        ResolvedImageSource resolved,
        WorkspaceLayout geometry,
        int previewWidthPercent,
        ViewMode viewMode,
        int sourceLineCount,
        bool showLineNumbers)
    {
        float dpiScale = geometry.DpiScale;
        int cellW = Math.Max(1, geometry.CellWidthPx);
        int cellH = Math.Max(8, geometry.CellHeightPx);
        (_, int contentWidthPx) = geometry.GetPreviewContentBounds(previewWidthPercent, viewMode);
        int textStartOffsetPx = geometry.GetTextStartOffsetPx(sourceLineCount, showLineNumbers);
        int maxW = Math.Max(48, contentWidthPx - textStartOffsetPx - 24);
        int maxH = Math.Max(2400, maxW * 4);

        if (resolved.IntrinsicSize is { IsValid: true } size)
        {
            float targetW = size.WidthPx * dpiScale;
            float targetH = size.HeightPx * dpiScale;
            if (inlineImage.PreferredWidthPx is > 0 && inlineImage.PreferredHeightPx is > 0)
            {
                targetW = inlineImage.PreferredWidthPx.Value * dpiScale;
                targetH = inlineImage.PreferredHeightPx.Value * dpiScale;
            }
            else if (inlineImage.PreferredHeightPx is > 0)
            {
                targetH = inlineImage.PreferredHeightPx.Value * dpiScale;
                targetW = targetH * (size.WidthPx / (float)size.HeightPx);
            }
            else if (inlineImage.PreferredWidthPx is > 0)
            {
                targetW = inlineImage.PreferredWidthPx.Value * dpiScale;
                targetH = targetW * (size.HeightPx / (float)size.WidthPx);
            }
            else if (inlineImage.WidthPercent is > 0 and <= 100)
            {
                targetW = maxW * (inlineImage.WidthPercent.Value / 100f);
                targetH = targetW * (size.HeightPx / (float)size.WidthPx);
            }

            float scale = Math.Min(1.0f, Math.Min(maxW / Math.Max(1f, targetW), maxH / Math.Max(1f, targetH)));
            return (Math.Max(8, (int)MathF.Round(targetW * scale)), Math.Max(8, (int)MathF.Round(targetH * scale)));
        }

        int fallbackW = inlineImage.PreferredWidthPx is > 0
            ? Math.Max(8, (int)MathF.Round(inlineImage.PreferredWidthPx.Value * dpiScale))
            : Math.Max(cellW * Math.Max(2, inlineImage.ColumnSpan), 24);
        int fallbackH = inlineImage.PreferredHeightPx is > 0
            ? Math.Max(8, (int)MathF.Round(inlineImage.PreferredHeightPx.Value * dpiScale))
            : cellH;
        return (Math.Min(maxW, fallbackW), Math.Min(maxH, fallbackH));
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
            return new ResolvedImageSource(null, false, false, null, null);
        }

        string trimmed = source.Trim();
        if (trimmed.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
        {
            return ResolveFromStore(trimmed, allowFetch: true, isRemote: false);
        }

        if (Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri))
        {
            if (uri.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase)
                || uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase))
            {
                return ResolveFromStore(trimmed, allowFetch: allowRemoteImages, isRemote: true);
            }

            if (uri.Scheme.Equals("file", StringComparison.OrdinalIgnoreCase))
            {
                string? localPath = TryGetLocalFilePath(uri);
                if (localPath is not null)
                {
                    return ProbeLocalPath(localPath, baseDir);
                }

                return new ResolvedImageSource(null, false, false, null, "Invalid file URI.");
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

    private ResolvedImageSource ResolveFromStore(string uri, bool allowFetch, bool isRemote)
    {
        RemoteImageResolution remote = _remoteImageStore.Resolve(uri, allowFetch);
        if (remote.Status == RemoteImageFetchStatus.Ready
            && !string.IsNullOrWhiteSpace(remote.CachedLocalPath)
            && _fileSystem.FileExists(remote.CachedLocalPath))
        {
            ImageDimensions? dims = _imageSizeReader.TryReadSize(remote.CachedLocalPath);
            if (dims is not { IsValid: true })
            {
                dims = null;
            }

            return new ResolvedImageSource(remote.CachedLocalPath, isRemote, IsRemoteLoading: false, dims, null);
        }

        return new ResolvedImageSource(
            null,
            isRemote,
            IsRemoteLoading: remote.Status == RemoteImageFetchStatus.Loading,
            null,
            remote.FailureReason);
    }

    private ResolvedImageSource ProbeLocalPath(string candidate, string baseDir)
    {
        string stripped = StripFragmentAndQuery(candidate);
        string? fullPath = TryResolveFullPath(stripped, baseDir);
        if (fullPath is null || !_fileSystem.FileExists(fullPath))
        {
            return new ResolvedImageSource(null, false, false, null, "Local file not found.");
        }

        ImageDimensions? dimensions = _imageSizeReader.TryReadSize(fullPath);
        if (dimensions is not { IsValid: true })
        {
            dimensions = null;
        }

        return new ResolvedImageSource(fullPath, false, false, dimensions, null);
    }

    private static string StripFragmentAndQuery(string path)
    {
        int hashIdx = path.IndexOf('#');
        int queryIdx = path.IndexOf('?');
        int cut = -1;
        if (hashIdx >= 0 && queryIdx >= 0)
        {
            cut = Math.Min(hashIdx, queryIdx);
        }
        else if (hashIdx >= 0)
        {
            cut = hashIdx;
        }
        else if (queryIdx >= 0)
        {
            cut = queryIdx;
        }

        return cut >= 0 ? path[..cut] : path;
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
        int maxH = Math.Max(2400, maxW * 4);
        float dpiScale = geometry.DpiScale;

        if (resolved.IntrinsicSize is { IsValid: true } size)
        {
            float targetW = size.WidthPx * dpiScale;
            float targetH = size.HeightPx * dpiScale;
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
            else if (image.WidthPercent is > 0 and <= 100)
            {
                targetW = maxW * (image.WidthPercent.Value / 100f);
                targetH = targetW * (size.HeightPx / (float)size.WidthPx);
            }

            float scale = Math.Min(1.0f, Math.Min(maxW / Math.Max(1f, targetW), maxH / Math.Max(1f, targetH)));
            int drawW = Math.Max(16, (int)MathF.Round(targetW * scale));
            int drawH = Math.Max(16, (int)MathF.Round(targetH * scale));
            return new ImageLayoutMetrics(drawW, drawH, drawH + ImageMarginPx);
        }

        int placeholderW = Math.Min(maxW, Math.Max(cellW * 32, 320));
        int placeholderH = Math.Max((cellH * 2) + 12, 48);
        return new ImageLayoutMetrics(placeholderW, placeholderH, placeholderH + PlaceholderMarginPx);
    }

    private static bool IsHiddenForTheme(ImageThemeVisibility visibility, bool isDarkTheme) => visibility switch
    {
        ImageThemeVisibility.DarkOnly => !isDarkTheme,
        ImageThemeVisibility.LightOnly => isDarkTheme,
        _ => false,
    };

    private static string SelectSource(string source, string? darkSource, string? lightSource, bool isDarkTheme)
        => isDarkTheme
            ? (darkSource ?? source)
            : (lightSource ?? source);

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
        ImageDimensions? IntrinsicSize,
        string? FailureReason);

    private readonly record struct ImageLayoutMetrics(
        int DrawWidthPx,
        int DrawHeightPx,
        int ReservedHeightPx);

    private readonly record struct MeasuredStripItem(
        ImageStripItem Item,
        string EffectiveSource,
        ResolvedImageSource Resolved,
        string Label,
        int WidthPx,
        int HeightPx,
        bool IsHidden);
}
