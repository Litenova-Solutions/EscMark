namespace EscMark.Linux.Typography;

/// <summary>
/// Cached rasterized glyph location and placement metrics inside <see cref="GlyphAtlas"/>.
/// </summary>
/// <param name="U0">Left normalized texture coordinate.</param>
/// <param name="V0">Top normalized texture coordinate.</param>
/// <param name="U1">Right normalized texture coordinate.</param>
/// <param name="V1">Bottom normalized texture coordinate.</param>
/// <param name="Width">Bitmap width in physical pixels.</param>
/// <param name="Height">Bitmap height in physical pixels.</param>
/// <param name="BearingX">Horizontal offset from cell origin to left edge of bitmap.</param>
/// <param name="BearingY">Vertical offset from baseline to top edge of bitmap.</param>
internal readonly record struct GlyphEntry(
    float U0,
    float V0,
    float U1,
    float V1,
    int Width,
    int Height,
    int BearingX,
    int BearingY);
