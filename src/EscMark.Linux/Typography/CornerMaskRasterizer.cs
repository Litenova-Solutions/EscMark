namespace EscMark.Linux.Typography;

/// <summary>
/// Rasterizes anti-aliased top-left quarter-circle fill and 1px stroke masks for rounded rectangles.
/// </summary>
internal sealed class CornerMaskRasterizer
{
    /// <summary>
    /// Rasterizes a <paramref name="radius"/> x <paramref name="radius"/> ARGB8888 white-alpha corner mask into <paramref name="destination"/>.
    /// </summary>
    /// <param name="radius">Corner radius in physical pixels.</param>
    /// <param name="strokeOnly">When <see langword="true"/>, emits a 1px curved outline instead of a filled quadrant.</param>
    /// <param name="destination">Target ARGB8888 pixel buffer of at least <c>radius * radius</c> elements.</param>
    public void Rasterize(int radius, bool strokeOnly, uint[] destination)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(radius);
        ArgumentNullException.ThrowIfNull(destination);

        int size = radius;
        for (int py = 0; py < size; py++)
        {
            int rowOffset = py * size;
            for (int px = 0; px < size; px++)
            {
                float dx = size - (px + 0.5f);
                float dy = size - (py + 0.5f);
                float dist = MathF.Sqrt((dx * dx) + (dy * dy));

                float coverage = strokeOnly
                    ? Math.Clamp(1.05f - MathF.Abs(dist - (size - 0.6f)), 0f, 1f)
                    : Math.Clamp(size - dist + 0.35f, 0f, 1f);

                byte alpha = (byte)MathF.Round(coverage * 255f);
                destination[rowOffset + px] = ((uint)alpha << 24) | 0x00FFFFFFu;
            }
        }
    }
}
