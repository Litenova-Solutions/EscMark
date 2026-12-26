using EscMark.Wayland.Abstractions.Surface;

namespace EscMark.Wayland.Raster;

/// <summary>
/// Blits tinted RGBA8888 alpha masks and glyph atlases onto an opaque BGRA8888 framebuffer with fast 1:1 and scaled/mirrored paths.
/// </summary>
internal sealed unsafe class TintedMaskBlitter
{
    public void Blit(
        uint* basePtr,
        int stridePixels,
        CpuRgbaImage image,
        SurfaceRect srcRect,
        SurfaceRect dstRect,
        SurfaceRect clippedDst,
        SurfaceColor tint,
        bool flipX,
        bool flipY)
    {
        SurfaceRect validSrc = srcRect.Intersect(new SurfaceRect(0, 0, image.Width, image.Height));
        if (validSrc.IsEmpty)
        {
            return;
        }

        if (!flipX && !flipY && srcRect.Width == dstRect.Width && srcRect.Height == dstRect.Height)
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
                    SimdBlender.BlendTintedRow1To1(dstRow, srcRow, width, tint.Red, tint.Green, tint.Blue, tint.Alpha);
                }
            }

            return;
        }

        for (int dy = clippedDst.Y; dy < clippedDst.Bottom; dy++)
        {
            int relY = flipY ? (dstRect.Bottom - 1 - dy) : (dy - dstRect.Y);
            int sy = srcRect.Y + (int)(((long)relY * srcRect.Height) / dstRect.Height);
            sy = Math.Clamp(sy, validSrc.Y, validSrc.Bottom - 1);
            uint* dstRow = basePtr + (dy * stridePixels);
            int srcRowBase = sy * image.Width;

            for (int dx = clippedDst.X; dx < clippedDst.Right; dx++)
            {
                int relX = flipX ? (dstRect.Right - 1 - dx) : (dx - dstRect.X);
                int sx = srcRect.X + (int)(((long)relX * srcRect.Width) / dstRect.Width);
                sx = Math.Clamp(sx, validSrc.X, validSrc.Right - 1);
                int idx = (srcRowBase + sx) * 4;
                int ma = image.Pixels[idx + 3];
                if (ma == 0)
                {
                    continue;
                }

                int ea = tint.Alpha == 255 ? ma : SimdBlender.Mul255(ma, tint.Alpha);
                if (ea == 0)
                {
                    continue;
                }

                int pr = image.Pixels[idx];
                int pg = image.Pixels[idx + 1];
                int pb = image.Pixels[idx + 2];
                int er;
                int eg;
                int eb;
                if (pr == 255 && pg == 255 && pb == 255)
                {
                    er = tint.Red;
                    eg = tint.Green;
                    eb = tint.Blue;
                }
                else
                {
                    er = SimdBlender.Mul255(pr, tint.Red);
                    eg = SimdBlender.Mul255(pg, tint.Green);
                    eb = SimdBlender.Mul255(pb, tint.Blue);
                }

                SimdBlender.BlendPixel(dstRow + dx, er, eg, eb, ea);
            }
        }
    }
}
