using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using EscMark.Wayland.Abstractions.Surface;

namespace EscMark.Wayland.Raster;

/// <summary>
/// Hardware-accelerated exact straight-alpha blender for opaque BGRA8888 framebuffers.
/// </summary>
internal sealed unsafe class SimdBlender
{
    private readonly bool _hasVector256 = Vector256.IsHardwareAccelerated;
    private readonly bool _hasVector128 = Vector128.IsHardwareAccelerated;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Div255(int t) => (t + 1 + (t >> 8)) >> 8;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Mul255(int a, int b) => Div255(a * b);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void BlendPixel(uint* dstPtr, int sr, int sg, int sb, int sa)
    {
        if (sa <= 0)
        {
            return;
        }

        if (sa >= 255)
        {
            *dstPtr = (uint)sb | ((uint)sg << 8) | ((uint)sr << 16) | 0xFF000000u;
            return;
        }

        uint d = *dstPtr;
        int invA = 255 - sa;
        int ob = Div255((sb * sa) + ((int)(d & 0xFFu) * invA));
        int og = Div255((sg * sa) + ((int)((d >> 8) & 0xFFu) * invA));
        int orr = Div255((sr * sa) + ((int)((d >> 16) & 0xFFu) * invA));
        *dstPtr = (uint)ob | ((uint)og << 8) | ((uint)orr << 16) | 0xFF000000u;
    }

    public static bool TryGetOneToOneMapping(
        SurfaceRect validSrc,
        SurfaceRect srcRect,
        SurfaceRect dstRect,
        SurfaceRect clippedDst,
        out int srcX,
        out int srcY,
        out int dstX,
        out int dstY,
        out int width,
        out int height)
    {
        srcX = srcRect.X + (clippedDst.X - dstRect.X);
        srcY = srcRect.Y + (clippedDst.Y - dstRect.Y);
        dstX = clippedDst.X;
        dstY = clippedDst.Y;
        width = clippedDst.Width;
        height = clippedDst.Height;

        if (srcX < validSrc.X)
        {
            int delta = validSrc.X - srcX;
            srcX = validSrc.X;
            dstX += delta;
            width -= delta;
        }

        if (srcY < validSrc.Y)
        {
            int delta = validSrc.Y - srcY;
            srcY = validSrc.Y;
            dstY += delta;
            height -= delta;
        }

        if (srcX + width > validSrc.Right)
        {
            width = validSrc.Right - srcX;
        }

        if (srcY + height > validSrc.Bottom)
        {
            height = validSrc.Bottom - srcY;
        }

        return width > 0 && height > 0;
    }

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
            dst[i] = (uint)ob | ((uint)og << 8) | ((uint)orr << 16) | 0xFF000000u;
        }
    }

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
}
