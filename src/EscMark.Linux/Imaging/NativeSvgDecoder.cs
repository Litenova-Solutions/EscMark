using System.Buffers;
using System.Runtime.InteropServices;
using System.Text;
using EscMark.Workbench.Abstractions.Platform;

namespace EscMark.Linux.Imaging;

/// <summary>
/// Optional runtime-bound native <c>librsvg-2.so.2</c> + <c>libcairo.so.2</c> SVG rasterizer with zero direct ELF links.
/// </summary>
internal static unsafe class NativeSvgDecoder
{
    private const int CairoFormatArgb32 = 0;
    private const int MaxRasterDimensionPx = 4096;
    private const int MaxSvgHeaderScanBytes = 16384;

    private static readonly byte[] DarkThemeStylesheet = "svg { color: #e6edf3; }"u8.ToArray();
    private static readonly byte[] LightThemeStylesheet = "svg { color: #1f2328; }"u8.ToArray();

    private static readonly NativeApi? Api = TryLoadApi();

    public static bool IsAvailable => Api is not null;

    public static bool IsSvgData(ReadOnlySpan<byte> data)
    {
        int i = 0;
        if (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF)
        {
            i = 3;
        }

        int scanLimit = Math.Min(data.Length, MaxSvgHeaderScanBytes);
        while (i < scanLimit)
        {
            while (i < scanLimit && data[i] is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n')
            {
                i++;
            }

            if (i + 4 > scanLimit || data[i] != (byte)'<')
            {
                return false;
            }

            if (MatchesSvgStartTag(data[i..scanLimit]))
            {
                return true;
            }

            if (i + 1 >= scanLimit)
            {
                return false;
            }

            // Skip XML comments <!-- ... -->.
            if (i + 3 < scanLimit && data[i + 1] == (byte)'!' && data[i + 2] == (byte)'-' && data[i + 3] == (byte)'-')
            {
                int endComment = data[(i + 4)..scanLimit].IndexOf("-->"u8);
                if (endComment < 0)
                {
                    return false;
                }

                i += 4 + endComment + 3;
                continue;
            }

            // Skip processing instructions <?xml ...?> and <?xml-stylesheet ...?>.
            if (data[i + 1] == (byte)'?')
            {
                int endPi = data[(i + 2)..scanLimit].IndexOf("?>"u8);
                if (endPi < 0)
                {
                    return false;
                }

                i += 2 + endPi + 2;
                continue;
            }

            // Skip <!DOCTYPE ...> including optional internal subset [...].
            if (data[i + 1] == (byte)'!')
            {
                int nextIndex = SkipBangDeclaration(data, i + 2, scanLimit);
                if (nextIndex < 0)
                {
                    return false;
                }

                i = nextIndex;
                continue;
            }

            return false;
        }

        return false;
    }

    public static ImageDimensions? TryReadDimensions(ReadOnlySpan<byte> svgBytes)
    {
        if (Api is not { } api || !IsSvgData(svgBytes))
        {
            return null;
        }

        nint handle = CreateHandle(api, svgBytes);
        if (handle == 0)
        {
            return null;
        }

        try
        {
            return TryGetDimensions(api, handle, out int width, out int height)
                ? new ImageDimensions(width, height)
                : null;
        }
        finally
        {
            api.GObjectUnref(handle);
        }
    }

    public static DecodedImageBuffer? TryDecodeRgba(
        ReadOnlySpan<byte> svgBytes,
        long maxDecodedBytes,
        int targetWidthPx = 0,
        int targetHeightPx = 0,
        bool? isDarkTheme = null)
    {
        if (Api is not { } api || !IsSvgData(svgBytes))
        {
            return null;
        }

        nint handle = CreateHandle(api, svgBytes);
        if (handle == 0)
        {
            return null;
        }

        try
        {
            if (isDarkTheme.HasValue && api.RsvgSetStylesheet is not null)
            {
                ApplyThemeStylesheet(api, handle, isDarkTheme.Value);
            }

            if (!TryGetDimensions(api, handle, out int width, out int height))
            {
                return null;
            }

            int rasterW = width;
            int rasterH = height;
            if (targetWidthPx > 0 && targetHeightPx > 0 && api.RsvgRenderDocument is not null)
            {
                double fitScale = Math.Min((double)targetWidthPx / width, (double)targetHeightPx / height);
                ClampDimensions(width * fitScale, height * fitScale, out rasterW, out rasterH);
            }
            else if (api.RsvgRenderDocument is not null && Math.Max(width, height) <= 512)
            {
                // Supersample small SVGs (such as 20px badges and icons) at 2x when no exact display size is requested.
                rasterW = Math.Min(MaxRasterDimensionPx, width * 2);
                rasterH = Math.Min(MaxRasterDimensionPx, height * 2);
            }

            long byteCountLong = (long)rasterW * rasterH * 4;
            if (byteCountLong <= 0 || byteCountLong > maxDecodedBytes || byteCountLong > int.MaxValue)
            {
                return null;
            }

            int byteCount = (int)byteCountLong;
            byte[] rented = ArrayPool<byte>.Shared.Rent(byteCount);
            bool succeeded = false;
            try
            {
                rented.AsSpan(0, byteCount).Clear();
                fixed (byte* dstPtr = rented)
                {
                    nint surface = api.CairoImageSurfaceCreateForData(dstPtr, CairoFormatArgb32, rasterW, rasterH, rasterW * 4);
                    if (surface == 0)
                    {
                        return null;
                    }

                    nint cr = 0;
                    try
                    {
                        cr = api.CairoCreate(surface);
                        if (cr == 0)
                        {
                            return null;
                        }

                        if (api.RsvgRenderDocument is not null)
                        {
                            RsvgRectangle viewport = new() { X = 0, Y = 0, Width = rasterW, Height = rasterH };
                            nint err = 0;
                            int ok = api.RsvgRenderDocument(handle, cr, &viewport, &err);
                            if (err != 0 && api.GErrorFree != null)
                            {
                                api.GErrorFree(err);
                            }

                            if (ok == 0)
                            {
                                return null;
                            }
                        }
                        else if (api.RsvgRenderCairo is not null)
                        {
                            if (api.RsvgRenderCairo(handle, cr) == 0)
                            {
                                return null;
                            }
                        }
                        else
                        {
                            return null;
                        }

                        api.CairoSurfaceFlush(surface);
                    }
                    finally
                    {
                        if (cr != 0)
                        {
                            api.CairoDestroy(cr);
                        }

                        api.CairoSurfaceDestroy(surface);
                    }

                    ConvertCairoArgb32ToStraightRgba8(dstPtr, byteCount);
                }

                succeeded = true;
                return new DecodedImageBuffer(rented, byteCount, new ImageDimensions(rasterW, rasterH));
            }
            finally
            {
                if (!succeeded)
                {
                    ArrayPool<byte>.Shared.Return(rented);
                }
            }
        }
        finally
        {
            api.GObjectUnref(handle);
        }
    }

    public static DecodedImageBuffer? TryDecodeSvgTextRgba(
        string svgXml,
        long maxDecodedBytes,
        int targetWidthPx = 0,
        int targetHeightPx = 0,
        bool? isDarkTheme = null)
    {
        if (string.IsNullOrWhiteSpace(svgXml))
        {
            return null;
        }

        int maxUtf8Bytes = Encoding.UTF8.GetMaxByteCount(svgXml.Length);
        byte[] rented = ArrayPool<byte>.Shared.Rent(maxUtf8Bytes);
        try
        {
            int written = Encoding.UTF8.GetBytes(svgXml, rented);
            return TryDecodeRgba(rented.AsSpan(0, written), maxDecodedBytes, targetWidthPx, targetHeightPx, isDarkTheme);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    private static bool MatchesSvgStartTag(ReadOnlySpan<byte> slice)
    {
        if (MatchesAsciiIgnoreCase(slice, "<svg"u8) && IsTagNameDelimiter(slice, 4))
        {
            return true;
        }

        if (MatchesAsciiIgnoreCase(slice, "<svg:svg"u8) && IsTagNameDelimiter(slice, 8))
        {
            return true;
        }

        return false;
    }

    private static bool IsTagNameDelimiter(ReadOnlySpan<byte> slice, int index)
        => index == slice.Length
            || slice[index] is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n' or (byte)'>' or (byte)'/';

    private static int SkipBangDeclaration(ReadOnlySpan<byte> data, int startIndex, int scanLimit)
    {
        int bracketDepth = 0;
        byte quote = 0;
        for (int i = startIndex; i < scanLimit; i++)
        {
            byte c = data[i];
            if (quote != 0)
            {
                if (c == quote)
                {
                    quote = 0;
                }

                continue;
            }

            if (c is (byte)'"' or (byte)'\'')
            {
                quote = c;
            }
            else if (c == (byte)'[')
            {
                bracketDepth++;
            }
            else if (c == (byte)']' && bracketDepth > 0)
            {
                bracketDepth--;
            }
            else if (c == (byte)'>' && bracketDepth == 0)
            {
                return i + 1;
            }
        }

        return -1;
    }

    private static void ApplyThemeStylesheet(NativeApi api, nint handle, bool isDarkTheme)
    {
        byte[] css = isDarkTheme ? DarkThemeStylesheet : LightThemeStylesheet;
        fixed (byte* cssPtr = css)
        {
            nint err = 0;
            _ = api.RsvgSetStylesheet(handle, cssPtr, (nuint)css.Length, &err);
            if (err != 0 && api.GErrorFree != null)
            {
                api.GErrorFree(err);
            }
        }
    }

    private static nint CreateHandle(NativeApi api, ReadOnlySpan<byte> svgBytes)
    {
        fixed (byte* dataPtr = svgBytes)
        {
            nint err = 0;
            nint handle = api.RsvgNewFromData(dataPtr, (nuint)svgBytes.Length, &err);
            if (err != 0 && api.GErrorFree != null)
            {
                api.GErrorFree(err);
            }

            return handle;
        }
    }

    private static bool TryGetDimensions(NativeApi api, nint handle, out int width, out int height)
    {
        double w = 0;
        double h = 0;

        if (api.RsvgGetIntrinsicSize is not null && api.RsvgGetIntrinsicSize(handle, &w, &h) != 0 && w > 0.5 && h > 0.5)
        {
            ClampDimensions(w, h, out width, out height);
            return true;
        }

        if (api.RsvgGetIntrinsicDimensions is not null)
        {
            int hasWidth = 0;
            int hasHeight = 0;
            int hasViewBox = 0;
            RsvgLength lengthW = default;
            RsvgLength lengthH = default;
            RsvgRectangle viewBox = default;
            api.RsvgGetIntrinsicDimensions(handle, &hasWidth, &lengthW, &hasHeight, &lengthH, &hasViewBox, &viewBox);

            if (hasViewBox != 0 && viewBox.Width > 0.5 && viewBox.Height > 0.5)
            {
                ClampDimensions(viewBox.Width, viewBox.Height, out width, out height);
                return true;
            }

            if (hasWidth != 0 && hasHeight != 0 && lengthW.Unit != 0 && lengthH.Unit != 0)
            {
                double pxW = ConvertLengthToPixels(lengthW);
                double pxH = ConvertLengthToPixels(lengthH);
                if (pxW > 0.5 && pxH > 0.5)
                {
                    ClampDimensions(pxW, pxH, out width, out height);
                    return true;
                }
            }
        }

        if (api.RsvgGetDimensions is not null)
        {
            RsvgDimensionData dims = default;
            api.RsvgGetDimensions(handle, &dims);
            if (dims.Width > 0 && dims.Height > 0)
            {
                ClampDimensions(dims.Width, dims.Height, out width, out height);
                return true;
            }
        }

        width = 0;
        height = 0;
        return false;
    }

    private static double ConvertLengthToPixels(RsvgLength length)
        => length.Unit switch
        {
            1 => length.Length, // PX
            2 => length.Length * 16.0, // EM
            3 => length.Length * 8.0, // EX
            4 => length.Length * 96.0, // IN
            5 => length.Length * (96.0 / 2.54), // CM
            6 => length.Length * (96.0 / 25.4), // MM
            7 => length.Length * (96.0 / 72.0), // PT
            8 => length.Length * 16.0, // PC
            _ => 0.0,
        };

    private static void ClampDimensions(double rawW, double rawH, out int width, out int height)
    {
        double maxSide = Math.Max(rawW, rawH);
        double scale = maxSide > MaxRasterDimensionPx ? MaxRasterDimensionPx / maxSide : 1.0;
        width = Math.Clamp((int)Math.Round(rawW * scale), 1, MaxRasterDimensionPx);
        height = Math.Clamp((int)Math.Round(rawH * scale), 1, MaxRasterDimensionPx);
    }

    private static void ConvertCairoArgb32ToStraightRgba8(byte* ptr, int byteCount)
    {
        for (int i = 0; i < byteCount; i += 4)
        {
            byte b = ptr[i];
            byte g = ptr[i + 1];
            byte r = ptr[i + 2];
            byte a = ptr[i + 3];

            if (a == 0)
            {
                ptr[i] = 0;
                ptr[i + 1] = 0;
                ptr[i + 2] = 0;
                ptr[i + 3] = 0;
            }
            else if (a == 255)
            {
                ptr[i] = r;
                ptr[i + 1] = g;
                ptr[i + 2] = b;
            }
            else
            {
                int half = a >> 1;
                ptr[i] = (byte)Math.Min(255, ((r * 255) + half) / a);
                ptr[i + 1] = (byte)Math.Min(255, ((g * 255) + half) / a);
                ptr[i + 2] = (byte)Math.Min(255, ((b * 255) + half) / a);
            }
        }
    }

    private static bool MatchesAsciiIgnoreCase(ReadOnlySpan<byte> span, ReadOnlySpan<byte> asciiLower)
    {
        if (span.Length < asciiLower.Length)
        {
            return false;
        }

        for (int i = 0; i < asciiLower.Length; i++)
        {
            byte c = span[i];
            if (c is >= (byte)'A' and <= (byte)'Z')
            {
                c = (byte)(c + 32);
            }

            if (c != asciiLower[i])
            {
                return false;
            }
        }

        return true;
    }

    private static NativeApi? TryLoadApi()
    {
        if (!TryLoadLibrary(["librsvg-2.so.2", "librsvg-2.so"], out nint rsvg)
            || !TryLoadLibrary(["libcairo.so.2", "libcairo.so"], out nint cairo)
            || !TryLoadLibrary(["libgobject-2.0.so.0", "libgobject-2.0.so"], out nint gobject))
        {
            return null;
        }

        _ = TryLoadLibrary(["libglib-2.0.so.0", "libglib-2.0.so"], out nint glib);

        if (!NativeLibrary.TryGetExport(rsvg, "rsvg_handle_new_from_data", out nint newFromData)
            || !NativeLibrary.TryGetExport(cairo, "cairo_image_surface_create_for_data", out nint createSurface)
            || !NativeLibrary.TryGetExport(cairo, "cairo_create", out nint cairoCreate)
            || !NativeLibrary.TryGetExport(cairo, "cairo_surface_flush", out nint surfaceFlush)
            || !NativeLibrary.TryGetExport(cairo, "cairo_destroy", out nint cairoDestroy)
            || !NativeLibrary.TryGetExport(cairo, "cairo_surface_destroy", out nint surfaceDestroy)
            || !NativeLibrary.TryGetExport(gobject, "g_object_unref", out nint unref))
        {
            return null;
        }

        NativeLibrary.TryGetExport(rsvg, "rsvg_handle_get_intrinsic_size_in_pixels", out nint getIntrinsic);
        NativeLibrary.TryGetExport(rsvg, "rsvg_handle_get_intrinsic_dimensions", out nint getIntrinsicDims);
        NativeLibrary.TryGetExport(rsvg, "rsvg_handle_get_dimensions", out nint getDims);
        NativeLibrary.TryGetExport(rsvg, "rsvg_handle_render_document", out nint renderDoc);
        NativeLibrary.TryGetExport(rsvg, "rsvg_handle_render_cairo", out nint renderCairo);
        NativeLibrary.TryGetExport(rsvg, "rsvg_handle_set_stylesheet", out nint setStylesheet);
        if ((getIntrinsic == 0 && getIntrinsicDims == 0 && getDims == 0) || (renderDoc == 0 && renderCairo == 0))
        {
            return null;
        }

        nint errorFree = 0;
        if (glib != 0)
        {
            NativeLibrary.TryGetExport(glib, "g_error_free", out errorFree);
        }

        return new NativeApi
        {
            RsvgNewFromData = (delegate* unmanaged[Cdecl]<byte*, nuint, nint*, nint>)newFromData,
            RsvgGetIntrinsicSize = (delegate* unmanaged[Cdecl]<nint, double*, double*, int>)getIntrinsic,
            RsvgGetIntrinsicDimensions = (delegate* unmanaged[Cdecl]<nint, int*, RsvgLength*, int*, RsvgLength*, int*, RsvgRectangle*, void>)getIntrinsicDims,
            RsvgGetDimensions = (delegate* unmanaged[Cdecl]<nint, RsvgDimensionData*, void>)getDims,
            RsvgRenderDocument = (delegate* unmanaged[Cdecl]<nint, nint, RsvgRectangle*, nint*, int>)renderDoc,
            RsvgRenderCairo = (delegate* unmanaged[Cdecl]<nint, nint, int>)renderCairo,
            RsvgSetStylesheet = (delegate* unmanaged[Cdecl]<nint, byte*, nuint, nint*, int>)setStylesheet,
            CairoImageSurfaceCreateForData = (delegate* unmanaged[Cdecl]<byte*, int, int, int, int, nint>)createSurface,
            CairoCreate = (delegate* unmanaged[Cdecl]<nint, nint>)cairoCreate,
            CairoSurfaceFlush = (delegate* unmanaged[Cdecl]<nint, void>)surfaceFlush,
            CairoDestroy = (delegate* unmanaged[Cdecl]<nint, void>)cairoDestroy,
            CairoSurfaceDestroy = (delegate* unmanaged[Cdecl]<nint, void>)surfaceDestroy,
            GObjectUnref = (delegate* unmanaged[Cdecl]<nint, void>)unref,
            GErrorFree = errorFree != 0 ? (delegate* unmanaged[Cdecl]<nint, void>)errorFree : null,
        };
    }

    private static bool TryLoadLibrary(ReadOnlySpan<string> candidates, out nint handle)
    {
        for (int i = 0; i < candidates.Length; i++)
        {
            if (NativeLibrary.TryLoad(candidates[i], out handle))
            {
                return true;
            }
        }

        handle = 0;
        return false;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RsvgDimensionData
    {
        public int Width;
        public int Height;
        public double Em;
        public double Ex;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RsvgLength
    {
        public double Length;
        public int Unit;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RsvgRectangle
    {
        public double X;
        public double Y;
        public double Width;
        public double Height;
    }

    private sealed class NativeApi
    {
        public required delegate* unmanaged[Cdecl]<byte*, nuint, nint*, nint> RsvgNewFromData;
        public delegate* unmanaged[Cdecl]<nint, double*, double*, int> RsvgGetIntrinsicSize;
        public delegate* unmanaged[Cdecl]<nint, int*, RsvgLength*, int*, RsvgLength*, int*, RsvgRectangle*, void> RsvgGetIntrinsicDimensions;
        public delegate* unmanaged[Cdecl]<nint, RsvgDimensionData*, void> RsvgGetDimensions;
        public delegate* unmanaged[Cdecl]<nint, nint, RsvgRectangle*, nint*, int> RsvgRenderDocument;
        public delegate* unmanaged[Cdecl]<nint, nint, int> RsvgRenderCairo;
        public delegate* unmanaged[Cdecl]<nint, byte*, nuint, nint*, int> RsvgSetStylesheet;
        public required delegate* unmanaged[Cdecl]<byte*, int, int, int, int, nint> CairoImageSurfaceCreateForData;
        public required delegate* unmanaged[Cdecl]<nint, nint> CairoCreate;
        public required delegate* unmanaged[Cdecl]<nint, void> CairoSurfaceFlush;
        public required delegate* unmanaged[Cdecl]<nint, void> CairoDestroy;
        public required delegate* unmanaged[Cdecl]<nint, void> CairoSurfaceDestroy;
        public required delegate* unmanaged[Cdecl]<nint, void> GObjectUnref;
        public delegate* unmanaged[Cdecl]<nint, void> GErrorFree;
    }
}
