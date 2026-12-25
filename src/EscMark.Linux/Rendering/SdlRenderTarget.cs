using System.Buffers;
using EscMark.Linux.Abstractions.Rendering;
using EscMark.Linux.Interop;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Linux.Rendering;

/// <summary>
/// <see cref="IRenderTarget"/> backed by a native SDL2 renderer handle (<c>SDL_Renderer*</c>).
/// </summary>
internal sealed unsafe class SdlRenderTarget : IRenderTarget
{
    private readonly nint _renderer;

    /// <summary>Wraps an active SDL2 renderer handle.</summary>
    /// <param name="renderer">Non-zero native SDL2 renderer handle.</param>
    public SdlRenderTarget(nint renderer)
    {
        if (renderer == 0)
        {
            throw new ArgumentException("SDL renderer handle cannot be zero.", nameof(renderer));
        }

        _renderer = renderer;
    }

    /// <inheritdoc />
    public string DisplayName => "SDL2 + FreeType GPU Atlas";

    /// <inheritdoc />
    public int OutputWidthPx
    {
        get
        {
            SdlBindings.GetRendererOutputSize(_renderer, out int width, out _);
            return width;
        }
    }

    /// <inheritdoc />
    public int OutputHeightPx
    {
        get
        {
            SdlBindings.GetRendererOutputSize(_renderer, out _, out int height);
            return height;
        }
    }

    /// <inheritdoc />
    public void Clear(RgbaColor color)
    {
        SdlBindings.RenderSetClipRect(_renderer, null);
        SdlBindings.SetRenderDrawColor(_renderer, color.Red, color.Green, color.Blue, 255);
        SdlBindings.RenderClear(_renderer);
    }

    /// <inheritdoc />
    public void SetClipRect(PaneRect? rect)
    {
        if (rect is { } r)
        {
            SdlBindings.SdlRect clip = new()
            {
                X = r.X,
                Y = r.Y,
                W = Math.Max(1, r.Width),
                H = Math.Max(1, r.Height),
            };
            SdlBindings.RenderSetClipRect(_renderer, &clip);
        }
        else
        {
            SdlBindings.RenderSetClipRect(_renderer, null);
        }
    }

    /// <inheritdoc />
    public nint CreateAtlasTexture(int width, int height)
    {
        nint texture = SdlBindings.CreateTexture(
            _renderer,
            SdlBindings.PixelFormatArgb8888,
            SdlBindings.TextureAccessStatic,
            width,
            height);
        if (texture != 0)
        {
            SdlBindings.SetTextureBlendMode(texture, SdlBindings.BlendModeBlend);
        }

        return texture;
    }

    /// <inheritdoc />
    public void UpdateAtlasTexture(nint texture, int x, int y, int width, int height, ReadOnlySpan<uint> argbPixels)
    {
        if (texture == 0 || width <= 0 || height <= 0)
        {
            return;
        }

        SdlBindings.SdlRect destRect = new() { X = x, Y = y, W = width, H = height };
        fixed (uint* pixelsPtr = argbPixels)
        {
            SdlBindings.UpdateTexture(texture, &destRect, pixelsPtr, width * 4);
        }
    }

    /// <inheritdoc />
    public nint CreateRgbaImage(int width, int height, ReadOnlySpan<byte> rgbaPixels)
    {
        nint texture = SdlBindings.CreateTexture(
            _renderer,
            SdlBindings.PixelFormatAbgr8888,
            SdlBindings.TextureAccessStatic,
            width,
            height);
        if (texture == 0)
        {
            return nint.Zero;
        }

        fixed (byte* rgbaPtr = rgbaPixels)
        {
            if (SdlBindings.UpdateTexture(texture, null, rgbaPtr, width * 4) != 0)
            {
                SdlBindings.DestroyTexture(texture);
                return nint.Zero;
            }
        }

        SdlBindings.SetTextureBlendMode(texture, SdlBindings.BlendModeBlend);
        SdlBindings.SetTextureScaleMode(texture, SdlBindings.ScaleModeLinear);
        return texture;
    }

    /// <inheritdoc />
    public void DestroyTexture(nint texture)
    {
        if (texture != 0)
        {
            SdlBindings.DestroyTexture(texture);
        }
    }

    /// <inheritdoc />
    public void DrawSolidGeometry(ReadOnlySpan<SdlBindings.SdlVertex> vertices, ReadOnlySpan<int> indices)
    {
        if (indices.IsEmpty)
        {
            return;
        }

        fixed (SdlBindings.SdlVertex* vPtr = vertices)
        fixed (int* iPtr = indices)
        {
            SdlBindings.RenderGeometry(_renderer, 0, vPtr, vertices.Length, iPtr, indices.Length);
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
        if (indices.IsEmpty)
        {
            return;
        }

        fixed (SdlBindings.SdlVertex* vPtr = vertices)
        fixed (int* iPtr = indices)
        {
            SdlBindings.RenderGeometry(_renderer, texture, vPtr, vertices.Length, iPtr, indices.Length);
        }
    }

    /// <inheritdoc />
    public void DrawImage(nint texture, int srcWidth, int srcHeight, PaneRect dstRect)
    {
        if (texture == 0 || !dstRect.IsVisible)
        {
            return;
        }

        var sdlDst = new SdlBindings.SdlRect
        {
            X = dstRect.X,
            Y = dstRect.Y,
            W = dstRect.Width,
            H = dstRect.Height,
        };
        SdlBindings.RenderCopy(_renderer, texture, nint.Zero, ref sdlDst);
    }

    /// <inheritdoc />
    public void CopyRgb24To(Span<byte> destinationRgb24)
    {
        SdlBindings.GetRendererOutputSize(_renderer, out int width, out int height);
        int pitch = width * 4;
        int argbBytes = height * pitch;
        byte[] pixels = ArrayPool<byte>.Shared.Rent(argbBytes);
        try
        {
            fixed (byte* srcPtr = pixels)
            {
                if (SdlBindings.RenderReadPixels(_renderer, null, SdlBindings.PixelFormatArgb8888, srcPtr, pitch) != 0)
                {
                    throw new InvalidOperationException("SDL_RenderReadPixels failed.");
                }

                fixed (byte* dstBase = destinationRgb24)
                {
                    byte* dst = dstBase;
                    byte* src = srcPtr;
                    byte* srcEnd = srcPtr + argbBytes;
                    while (src < srcEnd)
                    {
                        dst[0] = src[2];
                        dst[1] = src[1];
                        dst[2] = src[0];
                        src += 4;
                        dst += 3;
                    }
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(pixels);
        }
    }

    /// <inheritdoc />
    public void Present() => SdlBindings.RenderPresent(_renderer);
}
