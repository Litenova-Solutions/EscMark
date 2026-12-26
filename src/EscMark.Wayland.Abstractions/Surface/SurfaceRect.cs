namespace EscMark.Wayland.Abstractions.Surface;

/// <summary>
/// Immutable integer pixel rectangle in surface coordinates.
/// </summary>
/// <param name="X">Left edge coordinate in pixels.</param>
/// <param name="Y">Top edge coordinate in pixels.</param>
/// <param name="Width">Width in pixels.</param>
/// <param name="Height">Height in pixels.</param>
public readonly record struct SurfaceRect(int X, int Y, int Width, int Height)
{
    /// <summary>Empty zero-sized rectangle.</summary>
    public static SurfaceRect Empty => default;

    /// <summary>Right edge coordinate (exclusive).</summary>
    public int Right => X + Width;

    /// <summary>Bottom edge coordinate (exclusive).</summary>
    public int Bottom => Y + Height;

    /// <summary>Whether the rectangle covers at least one pixel.</summary>
    public bool IsEmpty => Width <= 0 || Height <= 0;

    /// <summary>Returns the intersection of this rectangle and <paramref name="other"/>, or <see cref="Empty"/> when disjoint.</summary>
    /// <param name="other">Rectangle to intersect with.</param>
    public SurfaceRect Intersect(SurfaceRect other)
    {
        int x0 = Math.Max(X, other.X);
        int y0 = Math.Max(Y, other.Y);
        int x1 = Math.Min(Right, other.Right);
        int y1 = Math.Min(Bottom, other.Bottom);
        return x1 > x0 && y1 > y0 ? new SurfaceRect(x0, y0, x1 - x0, y1 - y0) : Empty;
    }
}
