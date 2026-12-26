using EscMark.Wayland.Abstractions.Surface;

namespace EscMark.Wayland.Raster;

/// <summary>
/// Tightly packed RGBA8888 CPU image with row-major bytes ordered R, G, B, A per pixel.
/// </summary>
internal sealed class CpuRgbaImage
{
    public CpuRgbaImage(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width, nameof(width));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height, nameof(height));
        Width = width;
        Height = height;
        Pixels = new byte[width * height * 4];
    }

    public int Width { get; }

    public int Height { get; }

    public byte[] Pixels { get; }

    public void UpdateSubRect(SurfaceRect rect, ReadOnlySpan<byte> rgbaPixels, int strideBytes)
    {
        if (rect.IsEmpty || strideBytes <= 0)
        {
            return;
        }

        int dstX0 = Math.Max(0, rect.X);
        int dstY0 = Math.Max(0, rect.Y);
        int dstX1 = Math.Min(Width, rect.Right);
        int dstY1 = Math.Min(Height, rect.Bottom);
        if (dstX1 <= dstX0 || dstY1 <= dstY0)
        {
            return;
        }

        int srcX0 = dstX0 - rect.X;
        int srcY0 = dstY0 - rect.Y;
        int rowBytes = (dstX1 - dstX0) * 4;

        for (int y = dstY0; y < dstY1; y++)
        {
            long srcOffset = (long)(srcY0 + (y - dstY0)) * strideBytes + (long)srcX0 * 4;
            long dstOffset = ((long)y * Width + dstX0) * 4;
            if (srcOffset < 0 || srcOffset + rowBytes > rgbaPixels.Length)
            {
                return;
            }

            rgbaPixels.Slice((int)srcOffset, rowBytes).CopyTo(Pixels.AsSpan((int)dstOffset, rowBytes));
        }
    }
}
