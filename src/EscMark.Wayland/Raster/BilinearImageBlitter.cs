using System.Buffers;
using System.Runtime.CompilerServices;
using EscMark.Wayland.Abstractions.Surface;

namespace EscMark.Wayland.Raster;

/// <summary>
/// High-throughput RGBA8888 image blitter with a direct 1:1 path and parallel fixed-point bilinear scaling.
/// </summary>
internal sealed unsafe class BilinearImageBlitter
{
    private const int ParallelPixelThreshold = 32_768;
    private const int ParallelRowStripe = 16;

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void Blit(
        uint* basePtr,
        int stridePixels,
        CpuRgbaImage image,
        SurfaceRect srcRect,
        SurfaceRect dstRect,
        SurfaceRect clippedDst)
    {
        SurfaceRect validSrc = srcRect.Intersect(new SurfaceRect(0, 0, image.Width, image.Height));
        if (validSrc.IsEmpty)
        {
            return;
        }

        if (srcRect.Width == dstRect.Width && srcRect.Height == dstRect.Height)
        {
            if (!SimdBlender.TryGetOneToOneMapping(validSrc, srcRect, dstRect, clippedDst, out int srcX, out int srcY, out int dstX, out int dstY, out int width, out int height))
            {
                return;
            }

            fixed (byte* srcBase = image.Pixels)
            {
                int srcStrideBytes = image.Width * 4;
                if (height >= ParallelRowStripe * 2
                    && (long)width * height >= ParallelPixelThreshold
                    && Environment.ProcessorCount > 1)
                {
                    nint dstBaseAddr = (nint)basePtr;
                    nint srcBaseAddr = (nint)srcBase;
                    int stripeCount = (height + ParallelRowStripe - 1) / ParallelRowStripe;

                    Parallel.For(0, stripeCount, stripe =>
                    {
                        int r0 = stripe * ParallelRowStripe;
                        int r1 = Math.Min(height, r0 + ParallelRowStripe);
                        uint* dstPtr = (uint*)dstBaseAddr;
                        byte* srcPtr = (byte*)srcBaseAddr;
                        for (int row = r0; row < r1; row++)
                        {
                            uint* dstRow = dstPtr + (((dstY + row) * stridePixels) + dstX);
                            byte* srcRow = srcPtr + ((srcY + row) * srcStrideBytes) + (srcX * 4);
                            SimdBlender.BlitRgbaRow1To1(dstRow, srcRow, width);
                        }
                    });
                }
                else
                {
                    for (int row = 0; row < height; row++)
                    {
                        uint* dstRow = basePtr + (((dstY + row) * stridePixels) + dstX);
                        byte* srcRow = srcBase + ((srcY + row) * srcStrideBytes) + (srcX * 4);
                        SimdBlender.BlitRgbaRow1To1(dstRow, srcRow, width);
                    }
                }
            }

            return;
        }

        if ((long)srcRect.Width > (long)dstRect.Width * 2 || (long)srcRect.Height > (long)dstRect.Height * 2)
        {
            AreaImageDownsampler.Blit(basePtr, stridePixels, image, srcRect, dstRect, validSrc, clippedDst);
            return;
        }

        int dstW = clippedDst.Width;
        int dstH = clippedDst.Height;
        int[] x0Off = ArrayPool<int>.Shared.Rent(dstW);
        int[] x1Off = ArrayPool<int>.Shared.Rent(dstW);
        int[] wxArr = ArrayPool<int>.Shared.Rent(dstW);

        try
        {
            PrecomputeHorizontalMap(srcRect, dstRect, validSrc, clippedDst.X, dstW, x0Off, x1Off, wxArr);

            int imgWidth = image.Width;
            int imgStrideBytes = imgWidth * 4;
            int minY = validSrc.Y;
            int maxY = validSrc.Bottom - 1;
            float invDstH = 1.0f / dstRect.Height;
            int dstStartX = clippedDst.X;
            int dstStartY = clippedDst.Y;
            int dstRectY = dstRect.Y;
            int srcRectY = srcRect.Y;
            int srcRectH = srcRect.Height;

            fixed (byte* srcBase = image.Pixels)
            fixed (int* x0Ptr = x0Off)
            fixed (int* x1Ptr = x1Off)
            fixed (int* wxPtr = wxArr)
            {
                if (dstH >= ParallelRowStripe * 2
                    && (long)dstW * dstH >= ParallelPixelThreshold
                    && Environment.ProcessorCount > 1)
                {
                    nint dstBaseAddr = (nint)basePtr;
                    nint srcBaseAddr = (nint)srcBase;
                    nint x0Addr = (nint)x0Ptr;
                    nint x1Addr = (nint)x1Ptr;
                    nint wxAddr = (nint)wxPtr;
                    int stripeCount = (dstH + ParallelRowStripe - 1) / ParallelRowStripe;

                    Parallel.For(0, stripeCount, stripe =>
                    {
                        int yStart = dstStartY + (stripe * ParallelRowStripe);
                        int yEnd = Math.Min(dstStartY + dstH, yStart + ParallelRowStripe);
                        BlitRows(
                            (uint*)dstBaseAddr,
                            stridePixels,
                            (byte*)srcBaseAddr,
                            imgStrideBytes,
                            (int*)x0Addr,
                            (int*)x1Addr,
                            (int*)wxAddr,
                            dstStartX,
                            dstW,
                            yStart,
                            yEnd,
                            dstRectY,
                            srcRectY,
                            srcRectH,
                            invDstH,
                            minY,
                            maxY);
                    });
                }
                else
                {
                    BlitRows(
                        basePtr,
                        stridePixels,
                        srcBase,
                        imgStrideBytes,
                        x0Ptr,
                        x1Ptr,
                        wxPtr,
                        dstStartX,
                        dstW,
                        dstStartY,
                        dstStartY + dstH,
                        dstRectY,
                        srcRectY,
                        srcRectH,
                        invDstH,
                        minY,
                        maxY);
                }
            }
        }
        finally
        {
            ArrayPool<int>.Shared.Return(x0Off);
            ArrayPool<int>.Shared.Return(x1Off);
            ArrayPool<int>.Shared.Return(wxArr);
        }
    }

    private static void PrecomputeHorizontalMap(
        SurfaceRect srcRect,
        SurfaceRect dstRect,
        SurfaceRect validSrc,
        int startX,
        int width,
        int[] x0Off,
        int[] x1Off,
        int[] wxArr)
    {
        float invDstW = 1.0f / dstRect.Width;
        int minX = validSrc.X;
        int maxX = validSrc.Right - 1;

        for (int col = 0; col < width; col++)
        {
            int dx = startX + col;
            float fx = (((dx - dstRect.X) + 0.5f) * srcRect.Width * invDstW) - 0.5f + srcRect.X;
            int x0 = (int)MathF.Floor(fx);
            float tx = fx - x0;
            if (x0 < minX)
            {
                x0 = minX;
                tx = 0.0f;
            }
            else if (x0 >= maxX)
            {
                x0 = maxX;
                tx = 0.0f;
            }

            int x1 = x0 + 1;
            if (x1 > maxX)
            {
                x1 = maxX;
                tx = 0.0f;
            }

            x0Off[col] = x0 * 4;
            x1Off[col] = x1 * 4;
            wxArr[col] = (int)MathF.Round(tx * 256.0f);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void BlitRows(
        uint* basePtr,
        int stridePixels,
        byte* srcBase,
        int srcStrideBytes,
        int* x0Off,
        int* x1Off,
        int* wxArr,
        int dstStartX,
        int width,
        int yStart,
        int yEnd,
        int dstRectY,
        int srcRectY,
        int srcRectH,
        float invDstH,
        int minY,
        int maxY)
    {
        for (int dy = yStart; dy < yEnd; dy++)
        {
            float fy = (((dy - dstRectY) + 0.5f) * srcRectH * invDstH) - 0.5f + srcRectY;
            int y0 = (int)MathF.Floor(fy);
            float ty = fy - y0;
            if (y0 < minY)
            {
                y0 = minY;
                ty = 0.0f;
            }
            else if (y0 >= maxY)
            {
                y0 = maxY;
                ty = 0.0f;
            }

            int y1 = y0 + 1;
            if (y1 > maxY)
            {
                y1 = maxY;
                ty = 0.0f;
            }

            int wy = (int)MathF.Round(ty * 256.0f);
            int invWy = 256 - wy;
            byte* row0 = srcBase + (y0 * srcStrideBytes);
            byte* row1 = srcBase + (y1 * srcStrideBytes);
            uint* dstRow = basePtr + (dy * stridePixels) + dstStartX;

            for (int col = 0; col < width; col++)
            {
                int o0 = x0Off[col];
                int o1 = x1Off[col];
                uint p00 = *(uint*)(row0 + o0);
                uint p10 = *(uint*)(row0 + o1);
                uint p01 = *(uint*)(row1 + o0);
                uint p11 = *(uint*)(row1 + o1);

                uint orAlpha = (p00 | p10 | p01 | p11) & 0xFF000000u;
                if (orAlpha == 0u)
                {
                    continue;
                }

                if (p00 == p10 && p00 == p01 && p00 == p11)
                {
                    uint alpha = p00 >> 24;
                    if (alpha == 255u)
                    {
                        dstRow[col] = ((p00 & 0x00FF0000u) >> 16)
                            | (p00 & 0x0000FF00u)
                            | ((p00 & 0x000000FFu) << 16)
                            | 0xFF000000u;
                    }
                    else
                    {
                        SimdBlender.BlendPixel(
                            dstRow + col,
                            (int)(p00 & 0xFFu),
                            (int)((p00 >> 8) & 0xFFu),
                            (int)((p00 >> 16) & 0xFFu),
                            (int)alpha);
                    }

                    continue;
                }

                int wx = wxArr[col];
                int invWx = 256 - wx;
                int w00 = invWx * invWy;
                int w10 = wx * invWy;
                int w01 = invWx * wy;
                int w11 = wx * wy;

                if (((p00 & p10 & p01 & p11) & 0xFF000000u) == 0xFF000000u)
                {
                    int sr = (((int)(p00 & 0xFFu) * w00) + ((int)(p10 & 0xFFu) * w10) + ((int)(p01 & 0xFFu) * w01) + ((int)(p11 & 0xFFu) * w11) + 32768) >> 16;
                    int sg = (((int)((p00 >> 8) & 0xFFu) * w00) + ((int)((p10 >> 8) & 0xFFu) * w10) + ((int)((p01 >> 8) & 0xFFu) * w01) + ((int)((p11 >> 8) & 0xFFu) * w11) + 32768) >> 16;
                    int sb = (((int)((p00 >> 16) & 0xFFu) * w00) + ((int)((p10 >> 16) & 0xFFu) * w10) + ((int)((p01 >> 16) & 0xFFu) * w01) + ((int)((p11 >> 16) & 0xFFu) * w11) + 32768) >> 16;
                    dstRow[col] = (uint)sb | ((uint)sg << 8) | ((uint)sr << 16) | 0xFF000000u;
                }
                else
                {
                    int a00 = (int)(p00 >> 24);
                    int a10 = (int)(p10 >> 24);
                    int a01 = (int)(p01 >> 24);
                    int a11 = (int)(p11 >> 24);

                    int pr00 = SimdBlender.Mul255((int)(p00 & 0xFFu), a00);
                    int pr10 = SimdBlender.Mul255((int)(p10 & 0xFFu), a10);
                    int pr01 = SimdBlender.Mul255((int)(p01 & 0xFFu), a01);
                    int pr11 = SimdBlender.Mul255((int)(p11 & 0xFFu), a11);

                    int pg00 = SimdBlender.Mul255((int)((p00 >> 8) & 0xFFu), a00);
                    int pg10 = SimdBlender.Mul255((int)((p10 >> 8) & 0xFFu), a10);
                    int pg01 = SimdBlender.Mul255((int)((p01 >> 8) & 0xFFu), a01);
                    int pg11 = SimdBlender.Mul255((int)((p11 >> 8) & 0xFFu), a11);

                    int pb00 = SimdBlender.Mul255((int)((p00 >> 16) & 0xFFu), a00);
                    int pb10 = SimdBlender.Mul255((int)((p10 >> 16) & 0xFFu), a10);
                    int pb01 = SimdBlender.Mul255((int)((p01 >> 16) & 0xFFu), a01);
                    int pb11 = SimdBlender.Mul255((int)((p11 >> 16) & 0xFFu), a11);

                    int pr = ((pr00 * w00) + (pr10 * w10) + (pr01 * w01) + (pr11 * w11) + 32768) >> 16;
                    int pg = ((pg00 * w00) + (pg10 * w10) + (pg01 * w01) + (pg11 * w11) + 32768) >> 16;
                    int pb = ((pb00 * w00) + (pb10 * w10) + (pb01 * w01) + (pb11 * w11) + 32768) >> 16;
                    int pa = ((a00 * w00) + (a10 * w10) + (a01 * w01) + (a11 * w11) + 32768) >> 16;

                    if (pa <= 0)
                    {
                        continue;
                    }

                    if (pa >= 255)
                    {
                        dstRow[col] = (uint)Math.Clamp(pb, 0, 255)
                            | ((uint)Math.Clamp(pg, 0, 255) << 8)
                            | ((uint)Math.Clamp(pr, 0, 255) << 16)
                            | 0xFF000000u;
                    }
                    else
                    {
                        uint d = dstRow[col];
                        int invA = 255 - pa;
                        int ob = Math.Min(255, pb + SimdBlender.Div255((int)(d & 0xFFu) * invA));
                        int og = Math.Min(255, pg + SimdBlender.Div255((int)((d >> 8) & 0xFFu) * invA));
                        int orr = Math.Min(255, pr + SimdBlender.Div255((int)((d >> 16) & 0xFFu) * invA));
                        dstRow[col] = (uint)ob | ((uint)og << 8) | ((uint)orr << 16) | 0xFF000000u;
                    }
                }
            }
        }
    }
}
