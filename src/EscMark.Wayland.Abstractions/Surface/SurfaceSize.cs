namespace EscMark.Wayland.Abstractions.Surface;

/// <summary>
/// Immutable integer width and height pair.
/// </summary>
/// <param name="Width">Horizontal dimension in pixels.</param>
/// <param name="Height">Vertical dimension in pixels.</param>
public readonly record struct SurfaceSize(int Width, int Height)
{
    /// <summary>Whether both dimensions are strictly positive.</summary>
    public bool IsValid => Width > 0 && Height > 0;
}
