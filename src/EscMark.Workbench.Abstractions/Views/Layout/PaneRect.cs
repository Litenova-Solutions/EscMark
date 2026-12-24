namespace EscMark.Workbench.Abstractions.Views.Layout;

/// <summary>
/// An integer pixel rectangle representing a pane, divider, or chrome region.
/// </summary>
/// <param name="X">Left edge in physical pixels.</param>
/// <param name="Y">Top edge in physical pixels.</param>
/// <param name="Width">Width in physical pixels.</param>
/// <param name="Height">Height in physical pixels.</param>
public readonly record struct PaneRect(int X, int Y, int Width, int Height)
{
    /// <summary>Empty zero-sized rectangle.</summary>
    public static PaneRect Empty => new(0, 0, 0, 0);

    /// <summary>Right edge coordinate (<c>X + Width</c>).</summary>
    public int Right => X + Width;

    /// <summary>Bottom edge coordinate (<c>Y + Height</c>).</summary>
    public int Bottom => Y + Height;

    /// <summary>Whether the rectangle has positive area.</summary>
    public bool IsVisible => Width > 0 && Height > 0;

    /// <summary>Returns <see langword="true"/> when (<paramref name="px"/>, <paramref name="py"/>) lies inside the rectangle.</summary>
    /// <param name="px">Horizontal pixel coordinate to test.</param>
    /// <param name="py">Vertical pixel coordinate to test.</param>
    public bool Contains(int px, int py) => px >= X && px < Right && py >= Y && py < Bottom;

    /// <summary>Returns the intersection of this rectangle and <paramref name="other"/>, or <see cref="Empty"/> when disjoint.</summary>
    /// <param name="other">Rectangle to intersect with.</param>
    public PaneRect Intersect(PaneRect other)
    {
        int left = Math.Max(X, other.X);
        int top = Math.Max(Y, other.Y);
        int right = Math.Min(Right, other.Right);
        int bottom = Math.Min(Bottom, other.Bottom);
        return right > left && bottom > top
            ? new PaneRect(left, top, right - left, bottom - top)
            : Empty;
    }

    /// <summary>Returns a rectangle shrunk inward by <paramref name="horizontal"/> and <paramref name="vertical"/> pixels on each side.</summary>
    /// <param name="horizontal">Pixels to remove from both left and right edges.</param>
    /// <param name="vertical">Pixels to remove from both top and bottom edges.</param>
    public PaneRect Deflate(int horizontal, int vertical)
    {
        int width = Math.Max(0, Width - (horizontal * 2));
        int height = Math.Max(0, Height - (vertical * 2));
        return new PaneRect(X + horizontal, Y + vertical, width, height);
    }
}
