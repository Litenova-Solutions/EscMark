using EscMark.Wayland.Abstractions.Surface;

namespace EscMark.Wayland.Raster;

/// <summary>
/// Blits RGBA8888 images onto an opaque BGRA8888 framebuffer with a direct 1:1 path and bilinear filtering when scaled.
/// </summary>
internal sealed unsafe class BilinearImageBlitter
{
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
                for (int row = 0; row < height; row++)
                {
                    uint* dstRow = basePtr + (((dstY + row) * stridePixels) + dstX);
                    byte* srcRow = srcBase + ((((srcY + row) * image.Width) + srcX) * 4);
                    SimdBlender.BlendTintedRow1To1(dstRow, srcRow, width, 255, 255, 255, 255);
                }
            }

            return;
        }

        float invDstW = 1.0f / dstRect.Width;
        float invDstH = 1.0f / dstRect.Height;

        for (int dy = clippedDst.Y; dy < clippedDst.Bottom; dy++)
        {
            float fy = (((dy - dstRect.Y) + 0.5f) * srcRect.Height * invDstH) - 0.5f + srcRect.Y;
            int y0 = (int)MathF.Floor(fy);
            float ty = fy - y0;
            if (y0 < validSrc.Y)
            {
                y0 = validSrc.Y;
                ty = 0.0f;
            }
            else if (y0 > validSrc.Bottom - 1)
            {
                y0 = validSrc.Bottom - 1;
                ty = 0.0f;
            }

            int y1 = y0 + 1;
            if (y1 > validSrc.Bottom - 1)
            {
                y1 = validSrc.Bottom - 1;
                ty = 0.0f;
            }

            uint* dstRow = basePtr + (dy * stridePixels);

            for (int dx = clippedDst.X; dx < clippedDst.Right; dx++)
            {
                float fx = (((dx - dstRect.X) + 0.5f) * srcRect.Width * invDstW) - 0.5f + srcRect.X;
                int x0 = (int)MathF.Floor(fx);
                float tx = fx - x0;
                if (x0 < validSrc.X)
                {
                    x0 = validSrc.X;
                    tx = 0.0f;
                }
                else if (x0 > validSrc.Right - 1)
                {
                    x0 = validSrc.Right - 1;
                    tx = 0.0f;
                }

                int x1 = x0 + 1;
                if (x1 > validSrc.Right - 1)
                {
                    x1 = validSrc.Right - 1;
                    tx = 0.0f;
                }

                int i00 = ((y0 * image.Width) + x0) * 4;
                int i10 = ((y0 * image.Width) + x1) * 4;
                int i01 = ((y1 * image.Width) + x0) * 4;
                int i11 = ((y1 * image.Width) + x1) * 4;

                float rTop = image.Pixels[i00] + ((image.Pixels[i10] - image.Pixels[i00]) * tx);
                float rBot = image.Pixels[i01] + ((image.Pixels[i11] - image.Pixels[i01]) * tx);
                float gTop = image.Pixels[i00 + 1] + ((image.Pixels[i10 + 1] - image.Pixels[i00 + 1]) * tx);
                float gBot = image.Pixels[i01 + 1] + ((image.Pixels[i11 + 1] - image.Pixels[i01 + 1]) * tx);
                float bTop = image.Pixels[i00 + 2] + ((image.Pixels[i10 + 2] - image.Pixels[i00 + 2]) * tx);
                float bBot = image.Pixels[i01 + 2] + ((image.Pixels[i11 + 2] - image.Pixels[i01 + 2]) * tx);
                float aTop = image.Pixels[i00 + 3] + ((image.Pixels[i10 + 3] - image.Pixels[i00 + 3]) * tx);
                float aBot = image.Pixels[i01 + 3] + ((image.Pixels[i11 + 3] - image.Pixels[i01 + 3]) * tx);

                int sr = Math.Clamp((int)MathF.Round(rTop + ((rBot - rTop) * ty)), 0, 255);
                int sg = Math.Clamp((int)MathF.Round(gTop + ((gBot - gTop) * ty)), 0, 255);
                int sb = Math.Clamp((int)MathF.Round(bTop + ((bBot - bTop) * ty)), 0, 255);
                int sa = Math.Clamp((int)MathF.Round(aTop + ((aBot - aTop) * ty)), 0, 255);

                SimdBlender.BlendPixel(dstRow + dx, sr, sg, sb, sa);
            }
        }
    }
}
