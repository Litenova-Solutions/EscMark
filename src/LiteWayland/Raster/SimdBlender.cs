using System.Runtime.Intrinsics;

namespace LiteWayland.Raster;

/// <summary>
/// Hardware-accelerated exact straight-alpha blender for opaque BGRA8888 framebuffers.
/// Framebuffer pixels are little-endian uint values with byte 0 = B, byte 1 = G, byte 2 = R, byte 3 = A,
/// matching <c>SurfaceColor.ToBgra32()</c> and Wayland WL_SHM_FORMAT_ARGB8888.
/// All channel scaling uses the exact integer division by 255 identity Mul255,
/// so results match SDL2 SDL_BLENDMODE_BLEND bit for bit.
/// </summary>
internal sealed unsafe class SimdBlender
{
    private readonly bool _hasVector256 = Vector256.IsHardwareAccelerated;
    private readonly bool _hasVector128 = Vector128.IsHardwareAccelerated;

    /// <summary>Initializes a blender, caching the hardware acceleration probes for reuse across spans.</summary>
    public SimdBlender()
    {
    }

    /// <summary>Exact floor division t / 255 for products t in the range 0 to 65025.</summary>
    /// <param name="t">Sum of channel products in the range 0 to 65025.</param>
    /// <returns>Exact integer quotient t / 255 computed with shifts only.</returns>
    public static int Div255(int t) => (t + 1 + (t >> 8)) >> 8;

    /// <summary>Exact product a * b / 255 for inputs in the range 0 to 255.</summary>
    /// <param name="a">First multiplicand in the range 0 to 255.</param>
    /// <param name="b">Second multiplicand in the range 0 to 255.</param>
    /// <returns>Exact integer value of (a * b) / 255 computed with shifts only.</returns>
    public static int Mul255(int a, int b) => Div255(a * b);

    /// <summary>Fills a span of framebuffer pixels with one opaque BGRA value.</summary>
    /// <param name="dst">Destination pixel pointer.</param>
    /// <param name="count">Pixel count.</param>
    /// <param name="bgra">Opaque BGRA pixel value.</param>
    public void FillSpanOpaque(uint* dst, int count, uint bgra)
    {
        if (dst == null || count <= 0)
        {
            return;
        }

        int i = 0;
        if (_hasVector256)
        {
            Vector256<uint> wide = Vector256.Create(bgra);
            int limit = count & ~7;
            for (; i < limit; i += 8)
            {
                wide.Store(dst + i);
            }
        }

        if (_hasVector128)
        {
            Vector128<uint> narrow = Vector128.Create(bgra);
            int limit = count & ~3;
            for (; i < limit; i += 4)
            {
                narrow.Store(dst + i);
            }
        }

        for (; i < count; i++)
        {
            dst[i] = bgra;
        }
    }

    /// <summary>
    /// Blends a solid straight-alpha color over a span of opaque framebuffer pixels.
    /// Output alpha is always forced to 255 because the framebuffer is opaque.
    /// </summary>
    /// <param name="dst">Destination pixel pointer.</param>
    /// <param name="count">Pixel count.</param>
    /// <param name="sr">Source red channel.</param>
    /// <param name="sg">Source green channel.</param>
    /// <param name="sb">Source blue channel.</param>
    /// <param name="sa">Source alpha channel.</param>
    public void BlendSpanSolid(uint* dst, int count, byte sr, byte sg, byte sb, byte sa)
    {
        if (dst == null || count <= 0 || sa == 0)
        {
            return;
        }

        if (sa == 255)
        {
            uint bgra = (uint)sb | ((uint)sg << 8) | ((uint)sr << 16) | 0xFF000000u;
            FillSpanOpaque(dst, count, bgra);
            return;
        }

        int invA = 255 - sa;
        int offset = 0;

        if (_hasVector128 && count >= 4)
        {
            offset = BlendSpanSolidSimd(dst, count, sr, sg, sb, sa, invA);
        }

        for (int i = offset; i < count; i++)
        {
            uint d = dst[i];
            int ob = Div255(((int)(d & 0xFFu) * invA) + (sb * sa));
            int og = Div255(((int)((d >> 8) & 0xFFu) * invA) + (sg * sa));
            int orr = Div255(((int)((d >> 16) & 0xFFu) * invA) + (sr * sa));
            dst[i] = (uint)ob
                | ((uint)og << 8)
                | ((uint)orr << 16)
                | 0xFF000000u;
        }
    }

    /// <summary>
    /// Vector128 ushort blend core. Processes four pixels (16 bytes) per iteration by widening
    /// bytes to ushort lanes in framebuffer byte order B, G, R, A, blending eight channels at a
    /// time, and narrowing back. Lane order is preserved exactly because widen and narrow are
    /// per-lane operations with no cross-lane packing. Returns the first unprocessed pixel index.
    /// </summary>
    /// <param name="dst">Destination pixel pointer.</param>
    /// <param name="count">Total pixel count.</param>
    /// <param name="sr">Source red channel.</param>
    /// <param name="sg">Source green channel.</param>
    /// <param name="sb">Source blue channel.</param>
    /// <param name="sa">Source alpha channel.</param>
    /// <param name="invA">255 minus <paramref name="sa"/>.</param>
    /// <returns>First pixel index not handled by the vector loop.</returns>
    private static int BlendSpanSolidSimd(uint* dst, int count, byte sr, byte sg, byte sb, byte sa, int invA)
    {
        ushort* srcPtr = stackalloc ushort[8];
        srcPtr[0] = sb;
        srcPtr[1] = sg;
        srcPtr[2] = sr;
        srcPtr[3] = 255;
        srcPtr[4] = sb;
        srcPtr[5] = sg;
        srcPtr[6] = sr;
        srcPtr[7] = 255;

        ushort* maskPtr = stackalloc ushort[8];
        maskPtr[0] = 0;
        maskPtr[1] = 0;
        maskPtr[2] = 0;
        maskPtr[3] = 0xFFFF;
        maskPtr[4] = 0;
        maskPtr[5] = 0;
        maskPtr[6] = 0;
        maskPtr[7] = 0xFFFF;

        Vector128<ushort> srcVec = Vector128.Load(srcPtr);
        Vector128<ushort> alphaMask = Vector128.Load(maskPtr);

        Vector128<ushort> saVec = Vector128.Create((ushort)sa);
        Vector128<ushort> invVec = Vector128.Create((ushort)invA);
        Vector128<ushort> oneVec = Vector128.Create((ushort)1);
        Vector128<ushort> opaqueVec = Vector128.Create((ushort)255);

        int vecLimit = count & ~3;
        int i = 0;
        for (; i < vecLimit; i += 4)
        {
            Vector128<byte> bytes = Vector128.Load((byte*)(dst + i));
            Vector128<ushort> lo = Vector128.WidenLower(bytes);
            Vector128<ushort> hi = Vector128.WidenUpper(bytes);
            Vector128<ushort> rLo = BlendEightChannels(lo, srcVec, saVec, invVec, oneVec, alphaMask, opaqueVec);
            Vector128<ushort> rHi = BlendEightChannels(hi, srcVec, saVec, invVec, oneVec, alphaMask, opaqueVec);
            Vector128<byte> packed = Vector128.Narrow(rLo, rHi);
            packed.Store((byte*)(dst + i));
        }

        return i;
    }

    /// <summary>Blends eight byte channels held in ushort lanes with exact (s * a + d * (255 - a)) / 255 arithmetic.</summary>
    /// <param name="dstVec">Destination channels in B, G, R, A order for two pixels.</param>
    /// <param name="srcVec">Source channels in B, G, R, A order for two pixels.</param>
    /// <param name="saVec">Splat of source alpha.</param>
    /// <param name="invVec">Splat of 255 minus source alpha.</param>
    /// <param name="oneVec">Splat of constant 1 for exact Div255.</param>
    /// <param name="alphaMask">Lane mask selecting the two alpha lanes.</param>
    /// <param name="opaqueVec">Splat of 255 for forced opaque alpha lanes.</param>
    /// <returns>Blended channels with alpha lanes forced to 255.</returns>
    private static Vector128<ushort> BlendEightChannels(
        Vector128<ushort> dstVec,
        Vector128<ushort> srcVec,
        Vector128<ushort> saVec,
        Vector128<ushort> invVec,
        Vector128<ushort> oneVec,
        Vector128<ushort> alphaMask,
        Vector128<ushort> opaqueVec)
    {
        Vector128<ushort> t = Vector128.Add(
            Vector128.Multiply(srcVec, saVec),
            Vector128.Multiply(dstVec, invVec));
        Vector128<ushort> sum = Vector128.ShiftRightLogical(
            Vector128.Add(Vector128.Add(t, oneVec), Vector128.ShiftRightLogical(t, 8)), 8);
        return Vector128.ConditionalSelect(alphaMask, opaqueVec, sum);
    }

    /// <summary>
    /// Blends one row of tinted RGBA8888 source pixels over opaque BGRA8888 destination pixels.
    /// The effective source color is Mul255(source channel, tint channel) with effective alpha
    /// Mul255(source alpha, tint alpha), blended straight-alpha onto the destination.
    /// Pure white source pixels take a fast path that skips the RGB tint multiplies.
    /// </summary>
    /// <param name="dst">Destination pixel pointer.</param>
    /// <param name="srcRgba">Source RGBA8888 row pointer with byte 0 = R, byte 1 = G, byte 2 = B, byte 3 = A.</param>
    /// <param name="count">Pixel count.</param>
    /// <param name="tr">Tint red channel.</param>
    /// <param name="tg">Tint green channel.</param>
    /// <param name="tb">Tint blue channel.</param>
    /// <param name="ta">Tint alpha channel.</param>
    public static void BlendTintedRow1To1(uint* dst, byte* srcRgba, int count, byte tr, byte tg, byte tb, byte ta)
    {
        if (dst == null || srcRgba == null || count <= 0)
        {
            return;
        }

        for (int i = 0; i < count; i++)
        {
            uint packed = *(uint*)(srcRgba + (i * 4));
            if ((packed & 0xFF000000u) == 0)
            {
                continue;
            }

            int ma = (int)(packed >> 24);
            int ea = ta == 255 ? ma : Mul255(ma, ta);
            if (ea == 0)
            {
                continue;
            }

            int er;
            int eg;
            int eb;
            if ((packed & 0x00FFFFFFu) == 0x00FFFFFFu)
            {
                er = tr;
                eg = tg;
                eb = tb;
            }
            else
            {
                er = Mul255((int)(packed & 0xFFu), tr);
                eg = Mul255((int)((packed >> 8) & 0xFFu), tg);
                eb = Mul255((int)((packed >> 16) & 0xFFu), tb);
            }

            if (ea == 255)
            {
                dst[i] = (uint)eb | ((uint)eg << 8) | ((uint)er << 16) | 0xFF000000u;
            }
            else
            {
                uint d = dst[i];
                int invA = 255 - ea;
                int ob = Div255((eb * ea) + ((int)(d & 0xFFu) * invA));
                int og = Div255((eg * ea) + ((int)((d >> 8) & 0xFFu) * invA));
                int orr = Div255((er * ea) + ((int)((d >> 16) & 0xFFu) * invA));
                dst[i] = (uint)ob | ((uint)og << 8) | ((uint)orr << 16) | 0xFF000000u;
            }
        }
    }

    /// <summary>Converts a BGRA8888 framebuffer region to tightly packed RGB24 bytes.</summary>
    /// <param name="src">Source BGRA pixel pointer.</param>
    /// <param name="width">Region width in pixels.</param>
    /// <param name="height">Region height in pixels.</param>
    /// <param name="stridePixels">Source row stride in pixels.</param>
    /// <param name="destinationRgb24">Destination buffer with length at least width * height * 3.</param>
    public static void CopyBgraToRgb24(uint* src, int width, int height, int stridePixels, Span<byte> destinationRgb24)
    {
        if (src == null || width <= 0 || height <= 0 || stridePixels < width)
        {
            return;
        }

        long needed = (long)width * height * 3;
        if (destinationRgb24.Length < needed)
        {
            throw new ArgumentException("Destination buffer is too small for the requested RGB24 region.", nameof(destinationRgb24));
        }

        int di = 0;
        for (int y = 0; y < height; y++)
        {
            uint* row = src + (y * stridePixels);
            for (int x = 0; x < width; x++)
            {
                uint p = row[x];
                destinationRgb24[di++] = (byte)((p >> 16) & 0xFFu);
                destinationRgb24[di++] = (byte)((p >> 8) & 0xFFu);
                destinationRgb24[di++] = (byte)(p & 0xFFu);
            }
        }
    }
}
