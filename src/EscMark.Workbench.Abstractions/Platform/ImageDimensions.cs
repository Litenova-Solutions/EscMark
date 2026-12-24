namespace EscMark.Workbench.Abstractions.Platform;

/// <summary>
/// Intrinsic pixel dimensions read from an image file header without decoding the full bitmap.
/// </summary>
/// <param name="WidthPx">Intrinsic image width in pixels.</param>
/// <param name="HeightPx">Intrinsic image height in pixels.</param>
public readonly record struct ImageDimensions(int WidthPx, int HeightPx)
{
    /// <summary>
    /// Gets whether both width and height are strictly positive.
    /// </summary>
    public bool IsValid => WidthPx > 0 && HeightPx > 0;
}
