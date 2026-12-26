namespace EscMark.Wayland.Abstractions.Surface;

/// <summary>
/// 2D pixel drawing canvas supporting solid fills, scissor clipping, tinted RGBA alpha masks, and scaled image blits.
/// </summary>
public interface ISurfaceCanvas
{
    /// <summary>Current framebuffer width in physical pixels.</summary>
    int Width { get; }

    /// <summary>Current framebuffer height in physical pixels.</summary>
    int Height { get; }

    /// <summary>Clears the entire framebuffer to <paramref name="color"/> and resets the active clip rectangle.</summary>
    /// <param name="color">Opaque backdrop fill color.</param>
    void Clear(SurfaceColor color);

    /// <summary>Restricts subsequent draw calls to <paramref name="clipRect"/>, or clears clipping when <see langword="null"/>.</summary>
    /// <param name="clipRect">Inclusive physical-pixel clip rectangle, or <see langword="null"/> for the full canvas.</param>
    void SetClip(SurfaceRect? clipRect);

    /// <summary>Fills a rectangle at (<paramref name="x"/>, <paramref name="y"/>) with <paramref name="color"/> using straight-alpha blending.</summary>
    /// <param name="x">Left coordinate in pixels.</param>
    /// <param name="y">Top coordinate in pixels.</param>
    /// <param name="width">Width in pixels.</param>
    /// <param name="height">Height in pixels.</param>
    /// <param name="color">Fill color including alpha opacity.</param>
    void FillRect(int x, int y, int width, int height, SurfaceColor color);

    /// <summary>
    /// Blits a sub-rectangle from an RGBA8888 alpha mask or glyph atlas tinted by <paramref name="tint"/>.
    /// Supports both 1:1 blits and arbitrary destination scaling (used for glyphs, corner masks, and SDF icons).
    /// </summary>
    /// <param name="image">Uploaded RGBA8888 image handle.</param>
    /// <param name="srcRect">Source sub-rectangle in image pixels.</param>
    /// <param name="dstRect">Destination rectangle in canvas pixels.</param>
    /// <param name="tint">Color multiplier and opacity applied to the mask pixels.</param>
    /// <param name="flipX">Mirrors source pixels horizontally when <see langword="true"/>.</param>
    /// <param name="flipY">Mirrors source pixels vertically when <see langword="true"/>.</param>
    void BlitTintedRgba(SurfaceImageHandle image, SurfaceRect srcRect, SurfaceRect dstRect, SurfaceColor tint, bool flipX = false, bool flipY = false);

    /// <summary>
    /// Blits an uploaded RGBA8888 image using bilinear scaling from <paramref name="srcRect"/> to <paramref name="dstRect"/>.
    /// </summary>
    /// <param name="image">Uploaded RGBA8888 image handle.</param>
    /// <param name="srcRect">Source rectangle in image pixels.</param>
    /// <param name="dstRect">Destination rectangle in canvas pixels.</param>
    void BlitImage(SurfaceImageHandle image, SurfaceRect srcRect, SurfaceRect dstRect);

    /// <summary>Allocates a managed RGBA8888 image surface of the given dimensions.</summary>
    /// <param name="width">Image width in pixels.</param>
    /// <param name="height">Image height in pixels.</param>
    /// <returns>Typed image handle owned by this canvas.</returns>
    SurfaceImageHandle CreateRgbaImage(int width, int height);

    /// <summary>Updates a sub-rectangle of an allocated RGBA8888 image.</summary>
    /// <param name="image">Target image handle.</param>
    /// <param name="rect">Destination rectangle inside the image.</param>
    /// <param name="rgbaPixels">Tightly packed or pitched RGBA8888 pixel bytes.</param>
    /// <param name="strideBytes">Row stride in bytes of <paramref name="rgbaPixels"/>.</param>
    void UpdateRgbaImage(SurfaceImageHandle image, SurfaceRect rect, ReadOnlySpan<byte> rgbaPixels, int strideBytes);

    /// <summary>Releases pixel storage associated with <paramref name="image"/>.</summary>
    /// <param name="image">Handle to release.</param>
    void DestroyImage(SurfaceImageHandle image);

    /// <summary>Copies the current framebuffer pixels as tightly packed RGB24 bytes into <paramref name="destinationRgb24"/>.</summary>
    /// <param name="destinationRgb24">Destination buffer with length at least <c>Width * Height * 3</c>.</param>
    void CopyRgb24To(Span<byte> destinationRgb24);
}
