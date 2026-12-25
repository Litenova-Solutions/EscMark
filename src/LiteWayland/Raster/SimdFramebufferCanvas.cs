using LiteWayland.Abstractions.Surface;

namespace LiteWayland.Raster;

/// <summary>
/// CPU framebuffer canvas blending onto either a managed uint array or an unmanaged pixel buffer.
/// Managed buffers are pinned with fixed only for the duration of each draw call through a core
/// method that receives the pinned base pointer, so no raw pointer to managed memory is retained.
/// Unmanaged buffers are used directly. Every draw expands the accumulated damage rectangle.
/// </summary>
internal sealed unsafe class SimdFramebufferCanvas : ISurfaceCanvas, IDisposable
{
    private readonly CpuImageStore _images = new();
    private readonly SimdBlender _blender = new();

    private uint[]? _managedBuffer;
    private uint* _unmanagedBuffer;
    private int _stridePixels;
    private SurfaceRect _damageRect;
    private SurfaceRect? _clipRect;

    /// <summary>Initializes an unbound canvas. Call a Bind method before drawing.</summary>
    public SimdFramebufferCanvas()
    {
        Width = 0;
        Height = 0;
    }

    /// <summary>Current framebuffer width in physical pixels, or zero when unbound.</summary>
    public int Width { get; private set; }

    /// <summary>Current framebuffer height in physical pixels, or zero when unbound.</summary>
    public int Height { get; private set; }

    /// <summary>Binds the canvas to an unmanaged pixel buffer, for example a Wayland shared-memory mapping.</summary>
    /// <param name="pixels">First pixel of the unmanaged buffer.</param>
    /// <param name="width">Buffer width in pixels.</param>
    /// <param name="height">Buffer height in pixels.</param>
    /// <param name="stridePixels">Row stride in pixels, at least <paramref name="width"/>.</param>
    public void BindUnmanagedBuffer(uint* pixels, int width, int height, int stridePixels)
    {
        if (pixels == null)
        {
            throw new ArgumentNullException(nameof(pixels));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width, nameof(width));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height, nameof(height));
        if (stridePixels < width)
        {
            throw new ArgumentOutOfRangeException(nameof(stridePixels), "Stride must be at least the buffer width.");
        }

        _managedBuffer = null;
        _unmanagedBuffer = pixels;
        _stridePixels = stridePixels;
        Width = width;
        Height = height;
        _clipRect = null;
        MarkFullDamage();
    }

    /// <summary>Binds the canvas to a managed pixel array. The array is pinned per draw call, never retained as a pointer.</summary>
    /// <param name="pixels">Managed BGRA pixel array with length at least width * height.</param>
    /// <param name="width">Buffer width in pixels.</param>
    /// <param name="height">Buffer height in pixels.</param>
    public void BindManagedBuffer(uint[] pixels, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width, nameof(width));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height, nameof(height));
        if (pixels.Length < (long)width * height)
        {
            throw new ArgumentException("Managed buffer is too small for the requested dimensions.", nameof(pixels));
        }

        _unmanagedBuffer = null;
        _managedBuffer = pixels;
        _stridePixels = width;
        Width = width;
        Height = height;
        _clipRect = null;
        MarkFullDamage();
    }

    /// <summary>Returns the accumulated damage rectangle and resets it to empty.</summary>
    /// <returns>Union of all clipped destination rectangles since the last consume.</returns>
    public SurfaceRect ConsumeDamageRect()
    {
        SurfaceRect damage = _damageRect;
        _damageRect = SurfaceRect.Empty;
        return damage;
    }

    /// <summary>Marks the full canvas bounds as damaged.</summary>
    public void MarkFullDamage()
    {
        _damageRect = Width > 0 && Height > 0 ? new SurfaceRect(0, 0, Width, Height) : SurfaceRect.Empty;
    }

    /// <summary>Clears the entire framebuffer to an opaque color and resets the active clip rectangle.</summary>
    /// <param name="color">Backdrop fill color. Alpha is forced to 255.</param>
    public void Clear(SurfaceColor color)
    {
        _clipRect = null;
        if (Width <= 0 || Height <= 0)
        {
            return;
        }

        uint bgra = color.ToBgra32() | 0xFF000000u;
        if (_managedBuffer is { } managed)
        {
            fixed (uint* basePtr = managed)
            {
                ClearCore(basePtr, bgra);
            }
        }
        else if (_unmanagedBuffer != null)
        {
            ClearCore(_unmanagedBuffer, bgra);
        }

        MarkFullDamage();
    }

    /// <summary>Restricts subsequent draw calls to a rectangle clamped to the canvas, or clears clipping when null.</summary>
    /// <param name="clipRect">Clip rectangle, or <see langword="null"/> for the full canvas.</param>
    public void SetClip(SurfaceRect? clipRect)
    {
        if (clipRect is { } clip)
        {
            SurfaceRect full = new(0, 0, Width, Height);
            _clipRect = clip.Intersect(full);
            return;
        }

        _clipRect = null;
    }

    /// <summary>Fills a rectangle with straight-alpha blending when the color alpha is below 255.</summary>
    /// <param name="x">Left coordinate in pixels.</param>
    /// <param name="y">Top coordinate in pixels.</param>
    /// <param name="width">Width in pixels.</param>
    /// <param name="height">Height in pixels.</param>
    /// <param name="color">Fill color including alpha opacity.</param>
    public void FillRect(int x, int y, int width, int height, SurfaceColor color)
    {
        if (color.Alpha == 0 || width <= 0 || height <= 0)
        {
            return;
        }

        SurfaceRect rect = new SurfaceRect(x, y, width, height).Intersect(GetEffectiveClip());
        if (rect.IsEmpty)
        {
            return;
        }

        RecordDamage(rect);
        if (_managedBuffer is { } managed)
        {
            fixed (uint* basePtr = managed)
            {
                FillRectCore(basePtr, rect, color);
            }
        }
        else if (_unmanagedBuffer != null)
        {
            FillRectCore(_unmanagedBuffer, rect, color);
        }
    }

    /// <summary>Blits a tinted RGBA sub-rectangle at 1:1 scale or with nearest-neighbor scaling, supporting optional horizontal/vertical mirroring.</summary>
    /// <param name="image">Uploaded RGBA8888 image handle.</param>
    /// <param name="srcRect">Source sub-rectangle in image pixels.</param>
    /// <param name="dstRect">Destination rectangle in canvas pixels.</param>
    /// <param name="tint">Color multiplier and opacity applied to the mask pixels.</param>
    /// <param name="flipX">Mirrors source pixels horizontally when <see langword="true"/>.</param>
    /// <param name="flipY">Mirrors source pixels vertically when <see langword="true"/>.</param>
    public void BlitTintedRgba(SurfaceImageHandle image, SurfaceRect srcRect, SurfaceRect dstRect, SurfaceColor tint, bool flipX = false, bool flipY = false)
    {
        if (tint.Alpha == 0 || srcRect.IsEmpty || dstRect.IsEmpty)
        {
            return;
        }

        if (!_images.TryGet(image, out CpuRgbaImage? found) || found is null)
        {
            return;
        }

        CpuRgbaImage cpuImage = found;
        SurfaceRect clippedDst = dstRect.Intersect(GetEffectiveClip());
        if (clippedDst.IsEmpty)
        {
            return;
        }

        if (srcRect.Intersect(new SurfaceRect(0, 0, cpuImage.Width, cpuImage.Height)).IsEmpty)
        {
            return;
        }

        RecordDamage(clippedDst);
        if (_managedBuffer is { } managed)
        {
            fixed (uint* basePtr = managed)
            {
                BlitTintedCore(basePtr, cpuImage, srcRect, dstRect, clippedDst, tint, flipX, flipY);
            }
        }
        else if (_unmanagedBuffer != null)
        {
            BlitTintedCore(_unmanagedBuffer, cpuImage, srcRect, dstRect, clippedDst, tint, flipX, flipY);
        }
    }

    /// <summary>Blits an uploaded RGBA8888 image with bilinear scaling, or a direct 1:1 blend when sizes match.</summary>
    /// <param name="image">Uploaded RGBA8888 image handle.</param>
    /// <param name="srcRect">Source rectangle in image pixels.</param>
    /// <param name="dstRect">Destination rectangle in canvas pixels.</param>
    public void BlitImage(SurfaceImageHandle image, SurfaceRect srcRect, SurfaceRect dstRect)
    {
        if (srcRect.IsEmpty || dstRect.IsEmpty)
        {
            return;
        }

        if (!_images.TryGet(image, out CpuRgbaImage? found) || found is null)
        {
            return;
        }

        CpuRgbaImage cpuImage = found;
        SurfaceRect clippedDst = dstRect.Intersect(GetEffectiveClip());
        if (clippedDst.IsEmpty)
        {
            return;
        }

        if (srcRect.Intersect(new SurfaceRect(0, 0, cpuImage.Width, cpuImage.Height)).IsEmpty)
        {
            return;
        }

        RecordDamage(clippedDst);
        if (_managedBuffer is { } managed)
        {
            fixed (uint* basePtr = managed)
            {
                BlitImageCore(basePtr, cpuImage, srcRect, dstRect, clippedDst);
            }
        }
        else if (_unmanagedBuffer != null)
        {
            BlitImageCore(_unmanagedBuffer, cpuImage, srcRect, dstRect, clippedDst);
        }
    }

    /// <summary>Allocates a managed RGBA8888 image surface of the given dimensions.</summary>
    /// <param name="width">Image width in pixels.</param>
    /// <param name="height">Image height in pixels.</param>
    /// <returns>Typed image handle owned by this canvas.</returns>
    public SurfaceImageHandle CreateRgbaImage(int width, int height)
        => _images.Create(width, height);

    /// <summary>Updates a sub-rectangle of an allocated RGBA8888 image. Invalid handles are ignored.</summary>
    /// <param name="image">Target image handle.</param>
    /// <param name="rect">Destination rectangle inside the image.</param>
    /// <param name="rgbaPixels">Tightly packed or pitched RGBA8888 pixel bytes.</param>
    /// <param name="strideBytes">Row stride in bytes of <paramref name="rgbaPixels"/>.</param>
    public void UpdateRgbaImage(SurfaceImageHandle image, SurfaceRect rect, ReadOnlySpan<byte> rgbaPixels, int strideBytes)
    {
        if (!_images.TryGet(image, out CpuRgbaImage? found) || found is null)
        {
            return;
        }

        found.UpdateSubRect(rect, rgbaPixels, strideBytes);
    }

    /// <summary>Releases pixel storage associated with an image handle.</summary>
    /// <param name="image">Handle to release.</param>
    public void DestroyImage(SurfaceImageHandle image)
        => _images.Destroy(image);

    /// <summary>Copies the current framebuffer pixels as tightly packed RGB24 bytes.</summary>
    /// <param name="destinationRgb24">Destination buffer with length at least Width * Height * 3.</param>
    public void CopyRgb24To(Span<byte> destinationRgb24)
    {
        long needed = (long)Width * Height * 3;
        if (destinationRgb24.Length < needed)
        {
            throw new ArgumentException("Destination buffer is too small for the framebuffer RGB24 copy.", nameof(destinationRgb24));
        }

        if (Width <= 0 || Height <= 0)
        {
            return;
        }

        if (_managedBuffer is { } managed)
        {
            fixed (uint* basePtr = managed)
            {
                SimdBlender.CopyBgraToRgb24(basePtr, Width, Height, _stridePixels, destinationRgb24);
            }
        }
        else if (_unmanagedBuffer != null)
        {
            SimdBlender.CopyBgraToRgb24(_unmanagedBuffer, Width, Height, _stridePixels, destinationRgb24);
        }
    }

    /// <summary>Releases all owned images and drops buffer references.</summary>
    public void Dispose()
    {
        GC.SuppressFinalize(this);
        _images.Clear();
        _managedBuffer = null;
        _unmanagedBuffer = null;
    }

    /// <summary>Returns the active clip rectangle, or the full canvas when no clip is set.</summary>
    /// <returns>Effective clip rectangle within canvas bounds.</returns>
    private SurfaceRect GetEffectiveClip()
    {
        if (_clipRect is { } clip)
        {
            return clip;
        }

        return new SurfaceRect(0, 0, Width, Height);
    }

    /// <summary>Expands the accumulated damage rectangle to include a clipped destination rectangle.</summary>
    /// <param name="rect">Clipped destination rectangle to merge into the damage union.</param>
    private void RecordDamage(SurfaceRect rect)
    {
        if (rect.IsEmpty)
        {
            return;
        }

        if (_damageRect.IsEmpty)
        {
            _damageRect = rect;
            return;
        }

        int x0 = Math.Min(_damageRect.X, rect.X);
        int y0 = Math.Min(_damageRect.Y, rect.Y);
        int x1 = Math.Max(_damageRect.Right, rect.Right);
        int y1 = Math.Max(_damageRect.Bottom, rect.Bottom);
        _damageRect = new SurfaceRect(x0, y0, x1 - x0, y1 - y0);
    }

    /// <summary>Fills every row with one opaque BGRA value.</summary>
    /// <param name="basePtr">Pinned or unmanaged framebuffer base pointer.</param>
    /// <param name="bgra">Opaque BGRA fill value.</param>
    private void ClearCore(uint* basePtr, uint bgra)
    {
        for (int y = 0; y < Height; y++)
        {
            _blender.FillSpanOpaque(basePtr + (y * _stridePixels), Width, bgra);
        }
    }

    /// <summary>Fills a clipped rectangle row by row, blending when alpha is below 255.</summary>
    /// <param name="basePtr">Pinned or unmanaged framebuffer base pointer.</param>
    /// <param name="rect">Clipped destination rectangle.</param>
    /// <param name="color">Fill color including alpha opacity.</param>
    private void FillRectCore(uint* basePtr, SurfaceRect rect, SurfaceColor color)
    {
        if (color.Alpha == 255)
        {
            uint bgra = color.ToBgra32();
            for (int y = rect.Y; y < rect.Bottom; y++)
            {
                _blender.FillSpanOpaque(basePtr + (y * _stridePixels) + rect.X, rect.Width, bgra);
            }
        }
        else
        {
            for (int y = rect.Y; y < rect.Bottom; y++)
            {
                _blender.BlendSpanSolid(
                    basePtr + (y * _stridePixels) + rect.X,
                    rect.Width,
                    color.Red,
                    color.Green,
                    color.Blue,
                    color.Alpha);
            }
        }
    }

    /// <summary>Computes the adjusted 1:1 source and destination origin after clip and image bounds clipping.</summary>
    /// <param name="validSrc">Source rectangle already intersected with the image bounds.</param>
    /// <param name="srcRect">Original source rectangle.</param>
    /// <param name="dstRect">Original destination rectangle.</param>
    /// <param name="clippedDst">Destination rectangle clipped to the canvas and active clip.</param>
    /// <param name="srcX">Adjusted first source column.</param>
    /// <param name="srcY">Adjusted first source row.</param>
    /// <param name="dstX">Adjusted first destination column.</param>
    /// <param name="dstY">Adjusted first destination row.</param>
    /// <param name="width">Adjusted copy width in pixels.</param>
    /// <param name="height">Adjusted copy height in pixels.</param>
    /// <returns><see langword="true"/> when at least one pixel remains visible.</returns>
    private static bool TryGetOneToOneMapping(
        SurfaceRect validSrc,
        SurfaceRect srcRect,
        SurfaceRect dstRect,
        SurfaceRect clippedDst,
        out int srcX,
        out int srcY,
        out int dstX,
        out int dstY,
        out int width,
        out int height)
    {
        srcX = srcRect.X + (clippedDst.X - dstRect.X);
        srcY = srcRect.Y + (clippedDst.Y - dstRect.Y);
        dstX = clippedDst.X;
        dstY = clippedDst.Y;
        width = clippedDst.Width;
        height = clippedDst.Height;

        if (srcX < validSrc.X)
        {
            int delta = validSrc.X - srcX;
            srcX = validSrc.X;
            dstX += delta;
            width -= delta;
        }

        if (srcY < validSrc.Y)
        {
            int delta = validSrc.Y - srcY;
            srcY = validSrc.Y;
            dstY += delta;
            height -= delta;
        }

        if (srcX + width > validSrc.Right)
        {
            width = validSrc.Right - srcX;
        }

        if (srcY + height > validSrc.Bottom)
        {
            height = validSrc.Bottom - srcY;
        }

        return width > 0 && height > 0;
    }

    /// <summary>Blends one effective straight-alpha pixel over an opaque framebuffer pixel in place.</summary>
    /// <param name="dstPtr">Destination pixel pointer.</param>
    /// <param name="sr">Effective source red channel.</param>
    /// <param name="sg">Effective source green channel.</param>
    /// <param name="sb">Effective source blue channel.</param>
    /// <param name="sa">Effective source alpha channel.</param>
    private static void BlendPixel(uint* dstPtr, int sr, int sg, int sb, int sa)
    {
        if (sa <= 0)
        {
            return;
        }

        if (sa >= 255)
        {
            *dstPtr = (uint)sb | ((uint)sg << 8) | ((uint)sr << 16) | 0xFF000000u;
            return;
        }

        uint d = *dstPtr;
        int invA = 255 - sa;
        int ob = SimdBlender.Div255((sb * sa) + ((int)(d & 0xFFu) * invA));
        int og = SimdBlender.Div255((sg * sa) + ((int)((d >> 8) & 0xFFu) * invA));
        int orr = SimdBlender.Div255((sr * sa) + ((int)((d >> 16) & 0xFFu) * invA));
        *dstPtr = (uint)ob | ((uint)og << 8) | ((uint)orr << 16) | 0xFF000000u;
    }

    /// <summary>Tinted blit core with a fast 1:1 row path and a nearest-neighbor scaled path.</summary>
    /// <param name="basePtr">Pinned or unmanaged framebuffer base pointer.</param>
    /// <param name="image">Source image.</param>
    /// <param name="srcRect">Original source rectangle.</param>
    /// <param name="dstRect">Original destination rectangle.</param>
    /// <param name="clippedDst">Destination rectangle clipped to the canvas and active clip.</param>
    /// <param name="tint">Tint color multiplier and opacity.</param>
    /// <param name="flipX">Mirrors source pixels horizontally when <see langword="true"/>.</param>
    /// <param name="flipY">Mirrors source pixels vertically when <see langword="true"/>.</param>
    private void BlitTintedCore(
        uint* basePtr,
        CpuRgbaImage image,
        SurfaceRect srcRect,
        SurfaceRect dstRect,
        SurfaceRect clippedDst,
        SurfaceColor tint,
        bool flipX,
        bool flipY)
    {
        SurfaceRect validSrc = srcRect.Intersect(new SurfaceRect(0, 0, image.Width, image.Height));
        if (validSrc.IsEmpty)
        {
            return;
        }

        if (!flipX && !flipY && srcRect.Width == dstRect.Width && srcRect.Height == dstRect.Height)
        {
            if (!TryGetOneToOneMapping(validSrc, srcRect, dstRect, clippedDst, out int srcX, out int srcY, out int dstX, out int dstY, out int width, out int height))
            {
                return;
            }

            fixed (byte* srcBase = image.Pixels)
            {
                for (int row = 0; row < height; row++)
                {
                    uint* dstRow = basePtr + (((dstY + row) * _stridePixels) + dstX);
                    byte* srcRow = srcBase + ((((srcY + row) * image.Width) + srcX) * 4);
                    SimdBlender.BlendTintedRow1To1(dstRow, srcRow, width, tint.Red, tint.Green, tint.Blue, tint.Alpha);
                }
            }

            return;
        }

        for (int dy = clippedDst.Y; dy < clippedDst.Bottom; dy++)
        {
            int relY = flipY ? (dstRect.Bottom - 1 - dy) : (dy - dstRect.Y);
            int sy = srcRect.Y + (int)(((long)relY * srcRect.Height) / dstRect.Height);
            sy = Math.Clamp(sy, validSrc.Y, validSrc.Bottom - 1);
            uint* dstRow = basePtr + (dy * _stridePixels);
            int srcRowBase = sy * image.Width;

            for (int dx = clippedDst.X; dx < clippedDst.Right; dx++)
            {
                int relX = flipX ? (dstRect.Right - 1 - dx) : (dx - dstRect.X);
                int sx = srcRect.X + (int)(((long)relX * srcRect.Width) / dstRect.Width);
                sx = Math.Clamp(sx, validSrc.X, validSrc.Right - 1);
                int idx = ((srcRowBase + sx) * 4);
                int ma = image.Pixels[idx + 3];
                if (ma == 0)
                {
                    continue;
                }

                int ea = tint.Alpha == 255 ? ma : SimdBlender.Mul255(ma, tint.Alpha);
                if (ea == 0)
                {
                    continue;
                }

                int pr = image.Pixels[idx];
                int pg = image.Pixels[idx + 1];
                int pb = image.Pixels[idx + 2];
                int er;
                int eg;
                int eb;
                if (pr == 255 && pg == 255 && pb == 255)
                {
                    er = tint.Red;
                    eg = tint.Green;
                    eb = tint.Blue;
                }
                else
                {
                    er = SimdBlender.Mul255(pr, tint.Red);
                    eg = SimdBlender.Mul255(pg, tint.Green);
                    eb = SimdBlender.Mul255(pb, tint.Blue);
                }

                BlendPixel(dstRow + dx, er, eg, eb, ea);
            }
        }
    }

    /// <summary>Image blit core with a direct 1:1 white-tint row path and a bilinear scaled path.</summary>
    /// <param name="basePtr">Pinned or unmanaged framebuffer base pointer.</param>
    /// <param name="image">Source image.</param>
    /// <param name="srcRect">Original source rectangle.</param>
    /// <param name="dstRect">Original destination rectangle.</param>
    /// <param name="clippedDst">Destination rectangle clipped to the canvas and active clip.</param>
    private void BlitImageCore(
        uint* basePtr,
        CpuRgbaImage image,
        SurfaceRect srcRect,
        SurfaceRect dstRect,
        SurfaceRect clippedDst)
    {
        SurfaceRect validSrc = srcRect.Intersect(new SurfaceRect(0, 0, image.Width, image.Height));
        if (validSrc.IsEmpty)
        {
            return;
        }

        if (srcRect.Width == dstRect.Width && srcRect.Height == dstRect.Height)
        {
            if (!TryGetOneToOneMapping(validSrc, srcRect, dstRect, clippedDst, out int srcX, out int srcY, out int dstX, out int dstY, out int width, out int height))
            {
                return;
            }

            fixed (byte* srcBase = image.Pixels)
            {
                for (int row = 0; row < height; row++)
                {
                    uint* dstRow = basePtr + (((dstY + row) * _stridePixels) + dstX);
                    byte* srcRow = srcBase + ((((srcY + row) * image.Width) + srcX) * 4);
                    SimdBlender.BlendTintedRow1To1(dstRow, srcRow, width, 255, 255, 255, 255);
                }
            }

            return;
        }

        float invDstW = 1.0f / dstRect.Width;
        float invDstH = 1.0f / dstRect.Height;

        for (int dy = clippedDst.Y; dy < clippedDst.Bottom; dy++)
        {
            float fy = (((dy - dstRect.Y) + 0.5f) * srcRect.Height * invDstH) - 0.5f + srcRect.Y;
            int y0 = (int)MathF.Floor(fy);
            float ty = fy - y0;
            if (y0 < validSrc.Y)
            {
                y0 = validSrc.Y;
                ty = 0.0f;
            }
            else if (y0 > validSrc.Bottom - 1)
            {
                y0 = validSrc.Bottom - 1;
                ty = 0.0f;
            }

            int y1 = y0 + 1;
            if (y1 > validSrc.Bottom - 1)
            {
                y1 = validSrc.Bottom - 1;
                ty = 0.0f;
            }

            uint* dstRow = basePtr + (dy * _stridePixels);

            for (int dx = clippedDst.X; dx < clippedDst.Right; dx++)
            {
                float fx = (((dx - dstRect.X) + 0.5f) * srcRect.Width * invDstW) - 0.5f + srcRect.X;
                int x0 = (int)MathF.Floor(fx);
                float tx = fx - x0;
                if (x0 < validSrc.X)
                {
                    x0 = validSrc.X;
                    tx = 0.0f;
                }
                else if (x0 > validSrc.Right - 1)
                {
                    x0 = validSrc.Right - 1;
                    tx = 0.0f;
                }

                int x1 = x0 + 1;
                if (x1 > validSrc.Right - 1)
                {
                    x1 = validSrc.Right - 1;
                    tx = 0.0f;
                }

                int i00 = ((y0 * image.Width) + x0) * 4;
                int i10 = ((y0 * image.Width) + x1) * 4;
                int i01 = ((y1 * image.Width) + x0) * 4;
                int i11 = ((y1 * image.Width) + x1) * 4;

                float rTop = image.Pixels[i00] + ((image.Pixels[i10] - image.Pixels[i00]) * tx);
                float rBot = image.Pixels[i01] + ((image.Pixels[i11] - image.Pixels[i01]) * tx);
                float gTop = image.Pixels[i00 + 1] + ((image.Pixels[i10 + 1] - image.Pixels[i00 + 1]) * tx);
                float gBot = image.Pixels[i01 + 1] + ((image.Pixels[i11 + 1] - image.Pixels[i01 + 1]) * tx);
                float bTop = image.Pixels[i00 + 2] + ((image.Pixels[i10 + 2] - image.Pixels[i00 + 2]) * tx);
                float bBot = image.Pixels[i01 + 2] + ((image.Pixels[i11 + 2] - image.Pixels[i01 + 2]) * tx);
                float aTop = image.Pixels[i00 + 3] + ((image.Pixels[i10 + 3] - image.Pixels[i00 + 3]) * tx);
                float aBot = image.Pixels[i01 + 3] + ((image.Pixels[i11 + 3] - image.Pixels[i01 + 3]) * tx);

                int sr = Math.Clamp((int)MathF.Round(rTop + ((rBot - rTop) * ty)), 0, 255);
                int sg = Math.Clamp((int)MathF.Round(gTop + ((gBot - gTop) * ty)), 0, 255);
                int sb2 = Math.Clamp((int)MathF.Round(bTop + ((bBot - bTop) * ty)), 0, 255);
                int sa2 = Math.Clamp((int)MathF.Round(aTop + ((aBot - aTop) * ty)), 0, 255);

                BlendPixel(dstRow + dx, sr, sg, sb2, sa2);
            }
        }
    }
}
