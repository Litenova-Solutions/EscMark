namespace EscMark.Wayland.Abstractions.Surface;

/// <summary>
/// Immutable 32-bit RGBA color value for 2D surface rendering.
/// </summary>
/// <param name="Red">Red channel intensity (0 to 255).</param>
/// <param name="Green">Green channel intensity (0 to 255).</param>
/// <param name="Blue">Blue channel intensity (0 to 255).</param>
/// <param name="Alpha">Alpha opacity channel (0 = transparent, 255 = opaque).</param>
public readonly record struct SurfaceColor(byte Red, byte Green, byte Blue, byte Alpha = 255)
{
    /// <summary>Opaque white color.</summary>
    public static SurfaceColor White => new(255, 255, 255, 255);

    /// <summary>Fully transparent black color.</summary>
    public static SurfaceColor Transparent => new(0, 0, 0, 0);

    /// <summary>Packs this color into little-endian BGRA8888 format (Wayland <c>WL_SHM_FORMAT_ARGB8888</c>).</summary>
    public uint ToBgra32()
        => (uint)Blue | ((uint)Green << 8) | ((uint)Red << 16) | ((uint)Alpha << 24);
}
