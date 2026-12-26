using System.Runtime.InteropServices;
using EscMark.Linux.Abstractions.Rendering;
using EscMark.Linux.Interop;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Wayland.Abstractions.Surface;

namespace EscMark.Linux.Rendering;

/// <summary>
/// <see cref="IRenderTarget"/> backed by an <see cref="EscMark.Wayland"/> <see cref="IWindowSurface"/> SIMD BGRA8888 framebuffer.
/// </summary>
internal sealed class FramebufferRenderTarget : IRenderTarget
{
    private readonly IWindowSurface _surface;

    /// <summary>Creates a framebuffer render target backed by <paramref name="surface"/>.</summary>
    /// <param name="surface">Wayland SHM or offscreen pixel window surface.</param>
    public FramebufferRenderTarget(IWindowSurface surface)
    {
        ArgumentNullException.ThrowIfNull(surface);
        _surface = surface;
    }

    /// <inheritdoc />
    public string DisplayName => "EscMark.Wayland SIMD + FreeType";

    /// <inheritdoc />
    public int OutputWidthPx => _surface.Canvas.Width;

    /// <inheritdoc />
    public int OutputHeightPx => _surface.Canvas.Height;

    /// <inheritdoc />
    public void Clear(RgbaColor color)
        => _surface.Canvas.Clear(new SurfaceColor(color.Red, color.Green, color.Blue, 255));

    /// <inheritdoc />
    public void SetClipRect(PaneRect? rect)
    {
        if (rect is { } r)
        {
            _surface.Canvas.SetClip(new SurfaceRect(r.X, r.Y, Math.Max(1, r.Width), Math.Max(1, r.Height)));
        }
        else
        {
            _surface.Canvas.SetClip(null);
        }
    }

    /// <inheritdoc />
    public nint CreateAtlasTexture(int width, int height)
        => _surface.Canvas.CreateRgbaImage(width, height).Value;

    /// <inheritdoc />
    public void UpdateAtlasTexture(nint texture, int x, int y, int width, int height, ReadOnlySpan<uint> argbPixels)
    {
        if (texture == 0 || width <= 0 || height <= 0)
        {
            return;
        }

        // Atlas pixels are white RGB + alpha (0xAAFFFFFF), which is identical in ARGB8888 and RGBA8888 byte order.
        _surface.Canvas.UpdateRgbaImage(
            new SurfaceImageHandle((int)texture),
            new SurfaceRect(x, y, width, height),
            MemoryMarshal.AsBytes(argbPixels),
            width * 4);
    }

    /// <inheritdoc />
    public nint CreateRgbaImage(int width, int height, ReadOnlySpan<byte> rgbaPixels)
    {
        SurfaceImageHandle handle = _surface.Canvas.CreateRgbaImage(width, height);
        if (!handle.IsValid)
        {
            return nint.Zero;
        }

        _surface.Canvas.UpdateRgbaImage(handle, new SurfaceRect(0, 0, width, height), rgbaPixels, width * 4);
        return handle.Value;
    }

    /// <inheritdoc />
    public void DestroyTexture(nint texture)
    {
        if (texture != 0)
        {
            _surface.Canvas.DestroyImage(new SurfaceImageHandle((int)texture));
        }
    }

    /// <inheritdoc />
    public void DrawSolidGeometry(ReadOnlySpan<SdlBindings.SdlVertex> vertices, ReadOnlySpan<int> indices)
    {
        ISurfaceCanvas canvas = _surface.Canvas;
        int quadVertices = vertices.Length & ~3;
        for (int i = 0; i < quadVertices; i += 4)
        {
            ref readonly SdlBindings.SdlVertex v0 = ref vertices[i];
            ref readonly SdlBindings.SdlVertex v2 = ref vertices[i + 2];
            int x0 = (int)MathF.Floor(v0.Position.X);
            int y0 = (int)MathF.Floor(v0.Position.Y);
            int x1 = (int)MathF.Floor(v2.Position.X);
            int y1 = (int)MathF.Floor(v2.Position.Y);
            int w = x1 - x0;
            int h = y1 - y0;
            if (w <= 0 || h <= 0 || v0.Color.A == 0)
            {
                continue;
            }

            canvas.FillRect(x0, y0, w, h, new SurfaceColor(v0.Color.R, v0.Color.G, v0.Color.B, v0.Color.A));
        }
    }

    /// <inheritdoc />
    public void DrawTexturedGeometry(
        nint texture,
        int textureWidth,
        int textureHeight,
        ReadOnlySpan<SdlBindings.SdlVertex> vertices,
        ReadOnlySpan<int> indices)
    {
        if (texture == 0 || textureWidth <= 0 || textureHeight <= 0)
        {
            return;
        }

        ISurfaceCanvas canvas = _surface.Canvas;
        SurfaceImageHandle handle = new((int)texture);
        int quadVertices = vertices.Length & ~3;
        for (int i = 0; i < quadVertices; i += 4)
        {
            ref readonly SdlBindings.SdlVertex v0 = ref vertices[i];
            ref readonly SdlBindings.SdlVertex v2 = ref vertices[i + 2];
            int dx0 = (int)MathF.Floor(v0.Position.X);
            int dy0 = (int)MathF.Floor(v0.Position.Y);
            int dx1 = (int)MathF.Floor(v2.Position.X);
            int dy1 = (int)MathF.Floor(v2.Position.Y);
            int dw = dx1 - dx0;
            int dh = dy1 - dy0;
            if (dw <= 0 || dh <= 0 || v0.Color.A == 0)
            {
                continue;
            }

            bool flipX = v2.TexCoord.X < v0.TexCoord.X;
            bool flipY = v2.TexCoord.Y < v0.TexCoord.Y;
            float minU = flipX ? v2.TexCoord.X : v0.TexCoord.X;
            float maxU = flipX ? v0.TexCoord.X : v2.TexCoord.X;
            float minV = flipY ? v2.TexCoord.Y : v0.TexCoord.Y;
            float maxV = flipY ? v0.TexCoord.Y : v2.TexCoord.Y;

            int sx0 = (int)MathF.Round(minU * textureWidth);
            int sy0 = (int)MathF.Round(minV * textureHeight);
            int sx1 = (int)MathF.Round(maxU * textureWidth);
            int sy1 = (int)MathF.Round(maxV * textureHeight);
            int sw = sx1 - sx0;
            int sh = sy1 - sy0;
            if (sw <= 0 || sh <= 0)
            {
                continue;
            }

            canvas.BlitTintedRgba(
                handle,
                new SurfaceRect(sx0, sy0, sw, sh),
                new SurfaceRect(dx0, dy0, dw, dh),
                new SurfaceColor(v0.Color.R, v0.Color.G, v0.Color.B, v0.Color.A),
                flipX,
                flipY);
        }
    }

    /// <inheritdoc />
    public void DrawImage(nint texture, int srcWidth, int srcHeight, PaneRect dstRect)
    {
        if (texture == 0 || srcWidth <= 0 || srcHeight <= 0 || !dstRect.IsVisible)
        {
            return;
        }

        _surface.Canvas.BlitImage(
            new SurfaceImageHandle((int)texture),
            new SurfaceRect(0, 0, srcWidth, srcHeight),
            new SurfaceRect(dstRect.X, dstRect.Y, dstRect.Width, dstRect.Height));
    }

    /// <inheritdoc />
    public void CopyRgb24To(Span<byte> destinationRgb24)
        => _surface.Canvas.CopyRgb24To(destinationRgb24);

    /// <inheritdoc />
    public void Present() => _surface.Present();
}
