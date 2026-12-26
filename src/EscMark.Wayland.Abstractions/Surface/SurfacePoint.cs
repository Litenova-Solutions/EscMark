namespace EscMark.Wayland.Abstractions.Surface;

/// <summary>
/// Immutable integer 2D coordinate pair in logical or physical surface space.
/// </summary>
/// <param name="X">Horizontal coordinate.</param>
/// <param name="Y">Vertical coordinate.</param>
public readonly record struct SurfacePoint(int X, int Y);
