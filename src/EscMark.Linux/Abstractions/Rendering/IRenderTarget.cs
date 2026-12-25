using EscMark.Linux.Interop;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Linux.Abstractions.Rendering;

/// <summary>
/// Backend-neutral 2D render target implemented by both the SDL2 renderer and the direct Wayland/offscreen SIMD framebuffer compositor.
/// </summary>
internal interface IRenderTarget
{
    /// <summary>Human-readable renderer description displayed in the About dialog.</summary>
    string DisplayName { get; }

    /// <summary>Current physical output width in pixels.</summary>
    int OutputWidthPx { get; }

    /// <summary>Current physical output height in pixels.</summary>
    int OutputHeightPx { get; }

    /// <summary>Clears the entire target surface to <paramref name="color"/> and resets clipping.</summary>
    /// <param name="color">Opaque backdrop color.</param>
    void Clear(RgbaColor color);

    /// <summary>Applies a scissor clip rectangle, or clears clipping when <see langword="null"/>.</summary>
    /// <param name="rect">Physical pixel clip rectangle, or <see langword="null"/> to restore full target.</param>
    void SetClipRect(PaneRect? rect);

    /// <summary>Creates a mutable RGBA/ARGB alpha-mask atlas texture of the requested dimensions.</summary>
    /// <param name="width">Texture width in pixels.</param>
    /// <param name="height">Texture height in pixels.</param>
    /// <returns>Backend-specific non-zero texture handle.</returns>
    nint CreateAtlasTexture(int width, int height);

    /// <summary>Uploads a sub-rectangle of white-RGB + alpha pixels (<c>0xAAFFFFFF</c>) into an atlas texture.</summary>
    /// <param name="texture">Atlas texture handle created by <see cref="CreateAtlasTexture"/>.</param>
    /// <param name="x">Destination left pixel coordinate.</param>
    /// <param name="y">Destination top pixel coordinate.</param>
    /// <param name="width">Sub-rectangle width in pixels.</param>
    /// <param name="height">Sub-rectangle height in pixels.</param>
    /// <param name="argbPixels">Tightly packed 32-bit pixels (length at least <c>width * height</c>).</param>
    void UpdateAtlasTexture(nint texture, int x, int y, int width, int height, ReadOnlySpan<uint> argbPixels);

    /// <summary>Creates an immutable RGBA8888 image texture from decoded pixel bytes.</summary>
    /// <param name="width">Image width in pixels.</param>
    /// <param name="height">Image height in pixels.</param>
    /// <param name="rgbaPixels">Tightly packed RGBA8888 bytes.</param>
    /// <returns>Backend-specific texture handle, or zero on failure.</returns>
    nint CreateRgbaImage(int width, int height, ReadOnlySpan<byte> rgbaPixels);

    /// <summary>Destroys a texture previously created by this render target.</summary>
    /// <param name="texture">Texture handle to release.</param>
    void DestroyTexture(nint texture);

    /// <summary>Draws a batch of solid colored quads.</summary>
    /// <param name="vertices">Quad vertex array (4 vertices per quad).</param>
    /// <param name="indices">Triangle index array (6 indices per quad).</param>
    void DrawSolidGeometry(ReadOnlySpan<SdlBindings.SdlVertex> vertices, ReadOnlySpan<int> indices);

    /// <summary>Draws a batch of tinted textured quads sampling <paramref name="texture"/>.</summary>
    /// <param name="texture">Source texture handle.</param>
    /// <param name="textureWidth">Source texture width in pixels.</param>
    /// <param name="textureHeight">Source texture height in pixels.</param>
    /// <param name="vertices">Quad vertex array (4 vertices per quad).</param>
    /// <param name="indices">Triangle index array (6 indices per quad).</param>
    void DrawTexturedGeometry(nint texture, int textureWidth, int textureHeight, ReadOnlySpan<SdlBindings.SdlVertex> vertices, ReadOnlySpan<int> indices);

    /// <summary>Draws a scaled RGBA image texture into <paramref name="dstRect"/>.</summary>
    /// <param name="texture">Image texture handle created by <see cref="CreateRgbaImage"/>.</param>
    /// <param name="srcWidth">Intrinsic image width in pixels.</param>
    /// <param name="srcHeight">Intrinsic image height in pixels.</param>
    /// <param name="dstRect">Destination rectangle in physical pixels.</param>
    void DrawImage(nint texture, int srcWidth, int srcHeight, PaneRect dstRect);

    /// <summary>Copies the rendered framebuffer into <paramref name="destinationRgb24"/> as tightly packed RGB24 bytes.</summary>
    /// <param name="destinationRgb24">Destination buffer with length at least <c>OutputWidthPx * OutputHeightPx * 3</c>.</param>
    void CopyRgb24To(Span<byte> destinationRgb24);

    /// <summary>Presents the completed frame to the display surface.</summary>
    void Present();
}
