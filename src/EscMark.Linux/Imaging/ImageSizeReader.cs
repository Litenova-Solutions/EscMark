using EscMark.Workbench.Abstractions.Platform;

namespace EscMark.Linux.Imaging;

/// <summary>
/// Reads image pixel dimensions from file headers using <see cref="SimdImageDecoder"/> with a bounded timestamp cache.
/// </summary>
internal sealed class ImageSizeReader : IImageSizeReader
{
    private const int MaxCacheEntries = 256;

    private readonly SimdImageDecoder _decoder;
    private readonly Dictionary<string, CacheEntry> _cache = new(StringComparer.Ordinal);

    /// <summary>Creates an image header size reader backed by <paramref name="decoder"/>.</summary>
    /// <param name="decoder">Pure-C# SIMD image header prober.</param>
    public ImageSizeReader(SimdImageDecoder decoder)
    {
        ArgumentNullException.ThrowIfNull(decoder);
        _decoder = decoder;
    }

    /// <inheritdoc />
    public ImageDimensions? TryReadSize(string fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath))
        {
            return null;
        }

        FileInfo fileInfo;
        try
        {
            fileInfo = new FileInfo(fullPath);
            if (!fileInfo.Exists || fileInfo.Length <= 0)
            {
                _cache.Remove(fullPath);
                return null;
            }
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }

        DateTime lastWriteUtc = fileInfo.LastWriteTimeUtc;
        long length = fileInfo.Length;

        if (_cache.TryGetValue(fullPath, out CacheEntry cached)
            && cached.LastWriteTimeUtc == lastWriteUtc
            && cached.FileLength == length)
        {
            return cached.Dimensions;
        }

        ImageDimensions? dimensions = _decoder.TryReadDimensions(fullPath);
        if (_cache.Count >= MaxCacheEntries)
        {
            _cache.Clear();
        }

        _cache[fullPath] = new CacheEntry(lastWriteUtc, length, dimensions);
        return dimensions;
    }

    private readonly record struct CacheEntry(DateTime LastWriteTimeUtc, long FileLength, ImageDimensions? Dimensions);
}
