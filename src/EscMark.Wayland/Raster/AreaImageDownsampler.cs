using System.Runtime.CompilerServices;
using EscMark.Wayland.Abstractions.Surface;

namespace EscMark.Wayland.Raster;

/// <summary>
/// Premultiplied-alpha box/area downsampler for RGBA8888 images reduced by more than 2x on either axis.
/// </summary>
internal static unsafe class AreaImageDownsampler
{
    private const int ParallelPixelThreshold = 32_768;
    private const int ParallelRowStripe = 16;

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static void Blit(
        uint* basePtr,
        int stridePixels,
        CpuRgbaImage image,
        SurfaceRect srcRect,
        SurfaceRect dstRect,
        SurfaceRect validSrc,
        SurfaceRect clippedDst)
    {
        int dstW = clippedDst.Width;
        int dstH = clippedDst.Height;
        int dstStartX = clippedDst.X;
        int dstStartY = clippedDst.Y;
        int imgStrideBytes = image.Width * 4;
        float scaleX = (float)srcRect.Width / dstRect.Width;
        float scaleY = (float)srcRect.Height / dstRect.Height;
        int srcRectX = srcRect.X;
        int srcRectY = srcRect.Y;
        int dstRectX = dstRect.X;
        int dstRectY = dstRect.Y;
        int minX = validSrc.X;
        int minY = validSrc.Y;
        int maxRight = validSrc.Right;
        int maxBottom = validSrc.Bottom;

        fixed (byte* srcBase = image.Pixels)
        {
            if (dstH >= ParallelRowStripe * 2
                && (long)dstW * dstH >= ParallelPixelThreshold
                && Environment.ProcessorCount > 1)
            {
                nint dstBaseAddr = (nint)basePtr;
                nint srcBaseAddr = (nint)srcBase;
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
                        dstStartX,
                        dstW,
                        yStart,
                        yEnd,
                        dstRectX,
                        dstRectY,
                        srcRectX,
                        srcRectY,
                        scaleX,
                        scaleY,
                        minX,
                        minY,
                        maxRight,
                        maxBottom);
                });
            }
            else
            {
                BlitRows(
                    basePtr,
                    stridePixels,
                    srcBase,
                    imgStrideBytes,
                    dstStartX,
                    dstW,
                    dstStartY,
                    dstStartY + dstH,
                    dstRectX,
                    dstRectY,
                    srcRectX,
                    srcRectY,
                    scaleX,
                    scaleY,
                    minX,
                    minY,
                    maxRight,
                    maxBottom);
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void BlitRows(
        uint* basePtr,
        int stridePixels,
        byte* srcBase,
        int srcStrideBytes,
        int dstStartX,
        int width,
        int yStart,
        int yEnd,
        int dstRectX,
        int dstRectY,
        int srcRectX,
        int srcRectY,
        float scaleX,
        float scaleY,
        int minX,
        int minY,
        int maxRight,
        int maxBottom)
    {
        for (int dy = yStart; dy < yEnd; dy++)
        {
            float fy0 = ((dy - dstRectY) * scaleY) + srcRectY;
            float fy1 = ((dy - dstRectY + 1) * scaleY) + srcRectY;
            int sy0 = Math.Clamp((int)MathF.Floor(fy0), minY, maxBottom - 1);
            int sy1 = Math.Clamp((int)MathF.Ceiling(fy1), sy0 + 1, maxBottom);
            uint* dstRow = basePtr + (dy * stridePixels) + dstStartX;

            for (int col = 0; col < width; col++)
            {
                int dx = dstStartX + col;
                float fx0 = ((dx - dstRectX) * scaleX) + srcRectX;
                float fx1 = ((dx - dstRectX + 1) * scaleX) + srcRectX;
                int sx0 = Math.Clamp((int)MathF.Floor(fx0), minX, maxRight - 1);
                int sx1 = Math.Clamp((int)MathF.Ceiling(fx1), sx0 + 1, maxRight);

                long sumR = 0;
                long sumG = 0;
                long sumB = 0;
                long sumA = 0;
                long count = 0;

                for (int sy = sy0; sy < sy1; sy++)
                {
                    byte* srcRow = srcBase + (sy * srcStrideBytes);
                    for (int sx = sx0; sx < sx1; sx++)
                    {
                        uint p = *(uint*)(srcRow + (sx * 4));
                        int sa = (int)(p >> 24);
                        if (sa != 0)
                        {
                            sumR += (long)(p & 0xFFu) * sa;
                            sumG += (long)((p >> 8) & 0xFFu) * sa;
                            sumB += (long)((p >> 16) & 0xFFu) * sa;
                            sumA += sa;
                        }

                        count++;
                    }
                }

                if (sumA == 0 || count == 0)
                {
                    continue;
                }

                long denomRgb = count * 255L;
                int pa = (int)((sumA + (count >> 1)) / count);
                int pr = (int)((sumR + (denomRgb >> 1)) / denomRgb);
                int pg = (int)((sumG + (denomRgb >> 1)) / denomRgb);
                int pb = (int)((sumB + (denomRgb >> 1)) / denomRgb);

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
