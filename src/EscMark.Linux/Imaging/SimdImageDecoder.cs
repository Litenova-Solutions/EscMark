using System.Buffers;
using System.Buffers.Binary;
using System.IO.Compression;
using EscMark.Workbench.Abstractions.Platform;
using Sdcb.SimdCodecs.Abstractions;
using Sdcb.SimdCodecs.Bmp;
using Sdcb.SimdCodecs.Gif;
using Sdcb.SimdCodecs.Jpeg;
using Sdcb.SimdCodecs.Png;
using Sdcb.SimdCodecs.Webp;

namespace EscMark.Linux.Imaging;

/// <summary>
/// Pure-C# SIMD image header prober and RGBA8 decoder backed by <c>Sdcb.SimdCodecs</c> with pooled output buffers.
/// </summary>
internal sealed class SimdImageDecoder
{
    /// <summary>Maximum permitted image width or height in pixels.</summary>
    public const int MaxDimensionPx = 16384;

    private const int FastHeaderProbeBytes = 64;
    private const int SvgHeaderProbeBytes = 16 * 1024;
    private const int JpegHeaderProbeBytes = 64 * 1024;
    private const int MaxJpegHeaderScanBytes = 2 * 1024 * 1024;
    private const int MaxSvgzDecompressedBytes = 4 * 1024 * 1024;

    /// <summary>Checks whether <paramref name="width"/> and <paramref name="height"/> are positive and within safety bounds.</summary>
    public bool IsValidDimension(int width, int height)
        => width > 0 && height > 0 && width <= MaxDimensionPx && height <= MaxDimensionPx;

    /// <summary>Checks whether <paramref name="fullPath"/> has an SVG or gzip-compressed SVG extension.</summary>
    public bool IsSvgFileExtension(string fullPath)
        => fullPath.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)
            || fullPath.EndsWith(".svgz", StringComparison.OrdinalIgnoreCase);

    /// <summary>Checks whether <paramref name="fullPath"/> appears to be an SVG or SVGZ file by extension or leading header bytes.</summary>
    public bool IsSvgFile(string fullPath)
    {
        if (IsSvgFileExtension(fullPath))
        {
            return true;
        }

        try
        {
            using var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            Span<byte> header = stackalloc byte[FastHeaderProbeBytes];
            int bytesRead = ReadUpTo(stream, header);
            if (bytesRead < 4)
            {
                return false;
            }

            ReadOnlySpan<byte> probe = header[..bytesRead];
            if (PngImageDecoder.CanDecode(probe)
                || JpegImageDecoder.CanDecode(probe)
                || WebpImageDecoder.CanDecode(probe)
                || GifImageDecoder.CanDecode(probe)
                || BmpImageDecoder.CanDecode(probe))
            {
                return false;
            }

            if (IsGzipData(probe))
            {
                return TryProbeGzipSvg(stream);
            }

            if (LooksLikeXmlOrText(probe))
            {
                return TryProbeXmlSvg(stream, probe);
            }

            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return false;
        }
    }

    /// <summary>Checks whether <paramref name="data"/> begins with a supported raster, SVG, or gzip-compressed SVGZ signature.</summary>
    public bool CanDecodeBytes(ReadOnlySpan<byte> data)
    {
        if (data.Length < 10)
        {
            return false;
        }

        return PngImageDecoder.CanDecode(data)
            || JpegImageDecoder.CanDecode(data)
            || WebpImageDecoder.CanDecode(data)
            || GifImageDecoder.CanDecode(data)
            || BmpImageDecoder.CanDecode(data)
            || (NativeSvgDecoder.IsAvailable && (NativeSvgDecoder.IsSvgData(data) || IsGzipSvgData(data)));
    }

    /// <summary>Probes image dimensions from the leading file header bytes without decoding pixel payloads.</summary>
    /// <param name="fullPath">Absolute local path to the image file.</param>
    public ImageDimensions? TryReadDimensions(string fullPath)
    {
        try
        {
            using var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            Span<byte> header = stackalloc byte[FastHeaderProbeBytes];
            int bytesRead = ReadUpTo(stream, header);
            if (bytesRead < 10)
            {
                return null;
            }

            ReadOnlySpan<byte> probe = header[..bytesRead];
            if (TryParseFastHeaderDimensions(probe, out ImageDimensions fastDims))
            {
                return fastDims;
            }

            if (JpegImageDecoder.CanDecode(probe))
            {
                return TryReadJpegDimensions(stream, probe);
            }

            if (NativeSvgDecoder.IsAvailable)
            {
                if (IsGzipData(probe))
                {
                    return TryReadSvgzDimensions(stream);
                }

                if (LooksLikeXmlOrText(probe) && TryProbeXmlSvg(stream, probe))
                {
                    return TryReadSvgDimensions(stream);
                }
            }

            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException or ArgumentException or InvalidDataException)
        {
            return null;
        }
    }

    /// <summary>Reads and decodes a local image file into a pooled RGBA8 pixel buffer.</summary>
    /// <param name="fullPath">Absolute local path to the image file.</param>
    /// <param name="maxFileSizeBytes">Maximum allowed encoded file size in bytes.</param>
    /// <param name="maxDecodedBytes">Maximum allowed decoded RGBA8 byte size.</param>
    /// <param name="targetWidthPx">Optional target raster width in physical pixels for vector SVG/SVGZ images.</param>
    /// <param name="targetHeightPx">Optional target raster height in physical pixels for vector SVG/SVGZ images.</param>
    /// <param name="isDarkTheme">Optional theme polarity hint used for <c>currentColor</c> SVG rendering.</param>
    public DecodedImageBuffer? TryDecodeRgba(
        string fullPath,
        long maxFileSizeBytes,
        long maxDecodedBytes,
        int targetWidthPx = 0,
        int targetHeightPx = 0,
        bool? isDarkTheme = null)
    {
        byte[]? rentedFile = null;
        int fileLength;
        try
        {
            using var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (stream.Length <= 0 || stream.Length > maxFileSizeBytes)
            {
                return null;
            }

            fileLength = (int)stream.Length;
            rentedFile = ArrayPool<byte>.Shared.Rent(fileLength);
            int totalRead = ReadUpTo(stream, rentedFile.AsSpan(0, fileLength));
            if (totalRead != fileLength)
            {
                return null;
            }

            return TryDecodeRgbaBytes(rentedFile.AsSpan(0, fileLength), maxDecodedBytes, targetWidthPx, targetHeightPx, isDarkTheme);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
        finally
        {
            if (rentedFile is not null)
            {
                ArrayPool<byte>.Shared.Return(rentedFile);
            }
        }
    }

    /// <summary>Decodes raw encoded image bytes (raster, SVG, or SVGZ) into a pooled RGBA8 pixel buffer.</summary>
    /// <param name="data">Encoded image byte payload.</param>
    /// <param name="maxDecodedBytes">Maximum allowed decoded RGBA8 byte size.</param>
    /// <param name="targetWidthPx">Optional target raster width in physical pixels for vector SVG/SVGZ images.</param>
    /// <param name="targetHeightPx">Optional target raster height in physical pixels for vector SVG/SVGZ images.</param>
    /// <param name="isDarkTheme">Optional theme polarity hint used for <c>currentColor</c> SVG rendering.</param>
    public DecodedImageBuffer? TryDecodeRgbaFromBytes(
        ReadOnlySpan<byte> data,
        long maxDecodedBytes,
        int targetWidthPx = 0,
        int targetHeightPx = 0,
        bool? isDarkTheme = null)
        => TryDecodeRgbaBytes(data, maxDecodedBytes, targetWidthPx, targetHeightPx, isDarkTheme);

    private DecodedImageBuffer? TryDecodeRgbaBytes(
        ReadOnlySpan<byte> data,
        long maxDecodedBytes,
        int targetWidthPx,
        int targetHeightPx,
        bool? isDarkTheme)
    {
        try
        {
            if (PngImageDecoder.CanDecode(data))
            {
                return DecodeIntoPooled(data, PngImageDecoder.TryReadInfo, static (src, dst, _) => PngImageDecoder.TryDecodeIntoRgba8(src, dst), maxDecodedBytes);
            }

            if (JpegImageDecoder.CanDecode(data))
            {
                return DecodeIntoPooled(data, JpegImageDecoder.TryReadInfo, static (src, dst, _) => JpegImageDecoder.TryDecodeIntoRgba8(src, dst), maxDecodedBytes);
            }

            if (WebpImageDecoder.CanDecode(data))
            {
                return DecodeIntoPooled(
                    data,
                    WebpImageDecoder.TryReadInfo,
                    static (src, dst, w) => NativeWebpDecoder.TryDecodeRgba(src, dst, w) || WebpDecoder.TryDecodeTo(src, dst, w * 4),
                    maxDecodedBytes);
            }

            if (GifImageDecoder.CanDecode(data))
            {
                return DecodeIntoPooled(data, GifImageDecoder.TryReadInfo, static (src, dst, _) => GifImageDecoder.TryDecodeIntoRgba8(src, dst), maxDecodedBytes);
            }

            if (BmpImageDecoder.CanDecode(data))
            {
                return DecodeIntoPooled(data, BmpImageDecoder.TryReadInfo, static (src, dst, _) => BmpImageDecoder.TryDecodeIntoRgba8(src, dst), maxDecodedBytes);
            }

            if (NativeSvgDecoder.IsAvailable)
            {
                if (IsGzipData(data) && TryDecompressGzip(data, MaxSvgzDecompressedBytes, out byte[]? decompressed))
                {
                    return NativeSvgDecoder.IsSvgData(decompressed)
                        ? NativeSvgDecoder.TryDecodeRgba(decompressed, maxDecodedBytes, targetWidthPx, targetHeightPx, isDarkTheme)
                        : null;
                }

                if (NativeSvgDecoder.IsSvgData(data))
                {
                    return NativeSvgDecoder.TryDecodeRgba(data, maxDecodedBytes, targetWidthPx, targetHeightPx, isDarkTheme);
                }
            }

            return null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException or ArgumentException or FormatException or InvalidDataException)
        {
            return null;
        }
    }

    private DecodedImageBuffer? DecodeIntoPooled(
        ReadOnlySpan<byte> data,
        TryReadInfoDelegate readInfo,
        TryDecodeRgbaDelegate decodeInto,
        long maxDecodedBytes)
    {
        if (!readInfo(data, out ImageInfo info) || !IsValidDimension(info.Width, info.Height))
        {
            return null;
        }

        long byteCountLong = (long)info.Width * info.Height * 4;
        if (byteCountLong <= 0 || byteCountLong > maxDecodedBytes || byteCountLong > int.MaxValue)
        {
            return null;
        }

        int byteCount = (int)byteCountLong;
        byte[] rented = ArrayPool<byte>.Shared.Rent(byteCount);
        bool succeeded = false;
        try
        {
            succeeded = decodeInto(data, rented.AsSpan(0, byteCount), info.Width);
            if (!succeeded)
            {
                return null;
            }

            return new DecodedImageBuffer(rented, byteCount, new ImageDimensions(info.Width, info.Height));
        }
        finally
        {
            if (!succeeded)
            {
                ArrayPool<byte>.Shared.Return(rented);
            }
        }
    }

    private bool TryParseFastHeaderDimensions(ReadOnlySpan<byte> header, out ImageDimensions dimensions)
    {
        dimensions = default;
        if (PngImageDecoder.CanDecode(header))
        {
            return TryParsePngDimensions(header, out dimensions);
        }

        if (WebpImageDecoder.CanDecode(header))
        {
            return TryParseWebpDimensions(header, out dimensions);
        }

        if (GifImageDecoder.CanDecode(header))
        {
            return TryParseGifDimensions(header, out dimensions);
        }

        if (BmpImageDecoder.CanDecode(header))
        {
            return TryParseBmpDimensions(header, out dimensions);
        }

        return false;
    }

    private bool TryParsePngDimensions(ReadOnlySpan<byte> header, out ImageDimensions dimensions)
    {
        dimensions = default;
        if (header.Length < 24 || header[12] != (byte)'I' || header[13] != (byte)'H' || header[14] != (byte)'D' || header[15] != (byte)'R')
        {
            return false;
        }

        int width = BinaryPrimitives.ReadInt32BigEndian(header.Slice(16, 4));
        int height = BinaryPrimitives.ReadInt32BigEndian(header.Slice(20, 4));
        if (!IsValidDimension(width, height))
        {
            return false;
        }

        dimensions = new ImageDimensions(width, height);
        return true;
    }

    private bool TryParseGifDimensions(ReadOnlySpan<byte> header, out ImageDimensions dimensions)
    {
        dimensions = default;
        if (header.Length < 10)
        {
            return false;
        }

        int width = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(6, 2));
        int height = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(8, 2));
        if (!IsValidDimension(width, height))
        {
            return false;
        }

        dimensions = new ImageDimensions(width, height);
        return true;
    }

    private bool TryParseBmpDimensions(ReadOnlySpan<byte> header, out ImageDimensions dimensions)
    {
        dimensions = default;
        if (header.Length < 26)
        {
            return false;
        }

        int dibHeaderSize = BinaryPrimitives.ReadInt32LittleEndian(header.Slice(14, 4));
        int width;
        int height;
        if (dibHeaderSize == 12)
        {
            width = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(18, 2));
            height = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(20, 2));
        }
        else if (dibHeaderSize >= 40)
        {
            width = BinaryPrimitives.ReadInt32LittleEndian(header.Slice(18, 4));
            int rawHeight = BinaryPrimitives.ReadInt32LittleEndian(header.Slice(22, 4));
            height = rawHeight == int.MinValue ? 0 : Math.Abs(rawHeight);
        }
        else
        {
            return false;
        }

        if (!IsValidDimension(width, height))
        {
            return false;
        }

        dimensions = new ImageDimensions(width, height);
        return true;
    }

    private bool TryParseWebpDimensions(ReadOnlySpan<byte> header, out ImageDimensions dimensions)
    {
        dimensions = default;
        if (header.Length < 30)
        {
            return false;
        }

        int width = 0;
        int height = 0;
        ReadOnlySpan<byte> chunk = header.Slice(12, 4);
        if (chunk.SequenceEqual("VP8 "u8) && header[23] == 0x9D && header[24] == 0x01 && header[25] == 0x2A)
        {
            width = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(26, 2)) & 0x3FFF;
            height = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(28, 2)) & 0x3FFF;
        }
        else if (chunk.SequenceEqual("VP8L"u8) && header[20] == 0x2F)
        {
            uint bits = BinaryPrimitives.ReadUInt32LittleEndian(header.Slice(21, 4));
            width = (int)(bits & 0x3FFF) + 1;
            height = (int)((bits >> 14) & 0x3FFF) + 1;
        }
        else if (chunk.SequenceEqual("VP8X"u8))
        {
            width = 1 + (header[24] | (header[25] << 8) | (header[26] << 16));
            height = 1 + (header[27] | (header[28] << 8) | (header[29] << 16));
        }

        if (!IsValidDimension(width, height))
        {
            return false;
        }

        dimensions = new ImageDimensions(width, height);
        return true;
    }

    private static bool IsGzipData(ReadOnlySpan<byte> data)
        => data.Length >= 2 && data[0] == 0x1F && data[1] == 0x8B;

    private static bool IsGzipSvgData(ReadOnlySpan<byte> data)
    {
        if (!IsGzipData(data))
        {
            return false;
        }

        return TryDecompressGzipPrefix(data, SvgHeaderProbeBytes, out byte[]? prefix)
            && NativeSvgDecoder.IsSvgData(prefix);
    }

    private static bool LooksLikeXmlOrText(ReadOnlySpan<byte> probe)
    {
        int i = 0;
        if (probe.Length >= 3 && probe[0] == 0xEF && probe[1] == 0xBB && probe[2] == 0xBF)
        {
            i = 3;
        }

        while (i < probe.Length && probe[i] is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n')
        {
            i++;
        }

        return i < probe.Length && probe[i] == (byte)'<';
    }

    private static bool TryProbeXmlSvg(FileStream stream, ReadOnlySpan<byte> initialHeader)
    {
        if (NativeSvgDecoder.IsSvgData(initialHeader))
        {
            return true;
        }

        int probeLength = (int)Math.Min(stream.Length, SvgHeaderProbeBytes);
        if (probeLength <= initialHeader.Length)
        {
            return false;
        }

        byte[] rented = ArrayPool<byte>.Shared.Rent(probeLength);
        try
        {
            initialHeader.CopyTo(rented);
            stream.Position = initialHeader.Length;
            int additionalRead = ReadUpTo(stream, rented.AsSpan(initialHeader.Length, probeLength - initialHeader.Length));
            return NativeSvgDecoder.IsSvgData(rented.AsSpan(0, initialHeader.Length + additionalRead));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    private static bool TryProbeGzipSvg(FileStream stream)
    {
        stream.Position = 0;
        using var gzip = new GZipStream(stream, CompressionMode.Decompress, leaveOpen: true);
        byte[] rented = ArrayPool<byte>.Shared.Rent(SvgHeaderProbeBytes);
        try
        {
            int read = ReadUpTo(gzip, rented.AsSpan(0, SvgHeaderProbeBytes));
            return read > 0 && NativeSvgDecoder.IsSvgData(rented.AsSpan(0, read));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    private static ImageDimensions? TryReadSvgzDimensions(FileStream stream)
    {
        stream.Position = 0;
        if (!TryDecompressGzipStream(stream, MaxSvgzDecompressedBytes, out byte[]? decompressed))
        {
            return null;
        }

        return NativeSvgDecoder.IsSvgData(decompressed)
            ? NativeSvgDecoder.TryReadDimensions(decompressed)
            : null;
    }

    private static bool TryDecompressGzip(ReadOnlySpan<byte> compressed, int maxDecompressedBytes, out byte[]? decompressed)
    {
        decompressed = null;
        try
        {
            using var input = new MemoryStream(compressed.ToArray(), writable: false);
            return TryDecompressGzipStream(input, maxDecompressedBytes, out decompressed);
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    private static bool TryDecompressGzipPrefix(ReadOnlySpan<byte> compressed, int maxPrefixBytes, out byte[]? prefix)
    {
        prefix = null;
        try
        {
            using var input = new MemoryStream(compressed.ToArray(), writable: false);
            using var gzip = new GZipStream(input, CompressionMode.Decompress);
            byte[] buffer = new byte[maxPrefixBytes];
            int read = ReadUpTo(gzip, buffer);
            if (read <= 0)
            {
                return false;
            }

            prefix = read == buffer.Length ? buffer : buffer.AsSpan(0, read).ToArray();
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    private static bool TryDecompressGzipStream(Stream compressedStream, int maxDecompressedBytes, out byte[]? decompressed)
    {
        decompressed = null;
        try
        {
            using var gzip = new GZipStream(compressedStream, CompressionMode.Decompress, leaveOpen: true);
            using var output = new MemoryStream();
            byte[] chunk = ArrayPool<byte>.Shared.Rent(8192);
            try
            {
                int total = 0;
                while (true)
                {
                    int read = gzip.Read(chunk, 0, chunk.Length);
                    if (read <= 0)
                    {
                        break;
                    }

                    total += read;
                    if (total > maxDecompressedBytes)
                    {
                        return false;
                    }

                    output.Write(chunk, 0, read);
                }

                if (total == 0)
                {
                    return false;
                }

                decompressed = output.ToArray();
                return true;
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(chunk);
            }
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    private static ImageDimensions? TryReadSvgDimensions(FileStream stream)
    {
        if (stream.Length <= 0 || stream.Length > MaxJpegHeaderScanBytes)
        {
            return null;
        }

        int len = (int)stream.Length;
        byte[] rented = ArrayPool<byte>.Shared.Rent(len);
        try
        {
            stream.Position = 0;
            int read = ReadUpTo(stream, rented.AsSpan(0, len));
            return read == len ? NativeSvgDecoder.TryReadDimensions(rented.AsSpan(0, len)) : null;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    private ImageDimensions? TryReadJpegDimensions(FileStream stream, ReadOnlySpan<byte> initialHeader)
    {
        int probeLength = (int)Math.Min(stream.Length, JpegHeaderProbeBytes);
        ImageDimensions? result = TryReadJpegFromPrefix(stream, initialHeader, probeLength);
        if (result is not null || stream.Length <= JpegHeaderProbeBytes || stream.Length > MaxJpegHeaderScanBytes)
        {
            return result;
        }

        return TryReadJpegFromPrefix(stream, initialHeader, (int)stream.Length);
    }

    private ImageDimensions? TryReadJpegFromPrefix(FileStream stream, ReadOnlySpan<byte> initialHeader, int byteCount)
    {
        if (byteCount <= initialHeader.Length)
        {
            return JpegImageDecoder.TryReadInfo(initialHeader, out ImageInfo info) && IsValidDimension(info.Width, info.Height)
                ? new ImageDimensions(info.Width, info.Height)
                : null;
        }

        byte[] rented = ArrayPool<byte>.Shared.Rent(byteCount);
        try
        {
            initialHeader.CopyTo(rented);
            stream.Position = initialHeader.Length;
            int additionalRead = ReadUpTo(stream, rented.AsSpan(initialHeader.Length, byteCount - initialHeader.Length));
            ReadOnlySpan<byte> slice = rented.AsSpan(0, initialHeader.Length + additionalRead);
            return JpegImageDecoder.TryReadInfo(slice, out ImageInfo info) && IsValidDimension(info.Width, info.Height)
                ? new ImageDimensions(info.Width, info.Height)
                : null;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    private static int ReadUpTo(Stream stream, Span<byte> destination)
    {
        int total = 0;
        while (total < destination.Length)
        {
            int read = stream.Read(destination[total..]);
            if (read <= 0)
            {
                break;
            }

            total += read;
        }

        return total;
    }

    private delegate bool TryReadInfoDelegate(ReadOnlySpan<byte> data, out ImageInfo info);

    private delegate bool TryDecodeRgbaDelegate(ReadOnlySpan<byte> data, Span<byte> destination, int width);
}
