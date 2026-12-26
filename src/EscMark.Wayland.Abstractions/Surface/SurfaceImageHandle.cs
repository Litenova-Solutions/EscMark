namespace EscMark.Wayland.Abstractions.Surface;

/// <summary>
/// Typed identifier for an RGBA8888 image or atlas texture managed by an <see cref="ISurfaceCanvas"/>.
/// </summary>
/// <param name="Value">Positive handle value allocated by the canvas; zero represents an invalid handle.</param>
public readonly record struct SurfaceImageHandle(int Value)
{
    /// <summary>Invalid sentinel handle.</summary>
    public static SurfaceImageHandle Invalid => default;

    /// <summary>Whether this handle refers to a valid allocated image.</summary>
    public bool IsValid => Value > 0;
}
