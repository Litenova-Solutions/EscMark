using EscMark.Wayland.Abstractions.Surface;

namespace EscMark.Wayland.Raster;

/// <summary>
/// Thin CPU framebuffer canvas coordinating scissor clipping, damage tracking, image handles, and SIMD/bilinear blitters.
/// </summary>
internal sealed unsafe class SimdFramebufferCanvas : ISurfaceCanvas, IDisposable
{
    private readonly CpuImageStore _images = new();
    private readonly SimdBlender _blender = new();
    private readonly TintedMaskBlitter _maskBlitter = new();
    private readonly BilinearImageBlitter _imageBlitter = new();

    private uint[]? _managedBuffer;
    private uint* _unmanagedBuffer;
    private int _stridePixels;
    private SurfaceRect _damageRect;
    private SurfaceRect? _clipRect;

    public int Width { get; private set; }

    public int Height { get; private set; }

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

    public SurfaceRect ConsumeDamageRect()
    {
        SurfaceRect damage = _damageRect;
        _damageRect = SurfaceRect.Empty;
        return damage;
    }

    public void MarkFullDamage()
    {
        _damageRect = Width > 0 && Height > 0 ? new SurfaceRect(0, 0, Width, Height) : SurfaceRect.Empty;
    }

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

    public void SetClip(SurfaceRect? clipRect)
    {
        if (clipRect is { } clip)
        {
            _clipRect = clip.Intersect(new SurfaceRect(0, 0, Width, Height));
            return;
        }

        _clipRect = null;
    }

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

    public void BlitTintedRgba(SurfaceImageHandle image, SurfaceRect srcRect, SurfaceRect dstRect, SurfaceColor tint, bool flipX = false, bool flipY = false)
    {
        if (tint.Alpha == 0 || srcRect.IsEmpty || dstRect.IsEmpty)
        {
            return;
        }

        if (!_images.TryGet(image, out CpuRgbaImage? cpuImage) || cpuImage is null)
        {
            return;
        }

        SurfaceRect clippedDst = dstRect.Intersect(GetEffectiveClip());
        if (clippedDst.IsEmpty || srcRect.Intersect(new SurfaceRect(0, 0, cpuImage.Width, cpuImage.Height)).IsEmpty)
        {
            return;
        }

        RecordDamage(clippedDst);
        if (_managedBuffer is { } managed)
        {
            fixed (uint* basePtr = managed)
            {
                _maskBlitter.Blit(basePtr, _stridePixels, cpuImage, srcRect, dstRect, clippedDst, tint, flipX, flipY);
            }
        }
        else if (_unmanagedBuffer != null)
        {
            _maskBlitter.Blit(_unmanagedBuffer, _stridePixels, cpuImage, srcRect, dstRect, clippedDst, tint, flipX, flipY);
        }
    }

    public void BlitImage(SurfaceImageHandle image, SurfaceRect srcRect, SurfaceRect dstRect)
    {
        if (srcRect.IsEmpty || dstRect.IsEmpty)
        {
            return;
        }

        if (!_images.TryGet(image, out CpuRgbaImage? cpuImage) || cpuImage is null)
        {
            return;
        }

        SurfaceRect clippedDst = dstRect.Intersect(GetEffectiveClip());
        if (clippedDst.IsEmpty || srcRect.Intersect(new SurfaceRect(0, 0, cpuImage.Width, cpuImage.Height)).IsEmpty)
        {
            return;
        }

        RecordDamage(clippedDst);
        if (_managedBuffer is { } managed)
        {
            fixed (uint* basePtr = managed)
            {
                _imageBlitter.Blit(basePtr, _stridePixels, cpuImage, srcRect, dstRect, clippedDst);
            }
        }
        else if (_unmanagedBuffer != null)
        {
            _imageBlitter.Blit(_unmanagedBuffer, _stridePixels, cpuImage, srcRect, dstRect, clippedDst);
        }
    }

    public SurfaceImageHandle CreateRgbaImage(int width, int height)
        => _images.Create(width, height);

    public void UpdateRgbaImage(SurfaceImageHandle image, SurfaceRect rect, ReadOnlySpan<byte> rgbaPixels, int strideBytes)
    {
        if (_images.TryGet(image, out CpuRgbaImage? found) && found is not null)
        {
            found.UpdateSubRect(rect, rgbaPixels, strideBytes);
        }
    }

    public void DestroyImage(SurfaceImageHandle image)
        => _images.Destroy(image);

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

    public void Dispose()
    {
        GC.SuppressFinalize(this);
        _images.Clear();
        _managedBuffer = null;
        _unmanagedBuffer = null;
    }

    private SurfaceRect GetEffectiveClip()
        => _clipRect ?? new SurfaceRect(0, 0, Width, Height);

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

    private void ClearCore(uint* basePtr, uint bgra)
    {
        FillOpaqueRectCore(basePtr, new SurfaceRect(0, 0, Width, Height), bgra);
    }

    private void FillRectCore(uint* basePtr, SurfaceRect rect, SurfaceColor color)
    {
        if (color.Alpha == 255)
        {
            FillOpaqueRectCore(basePtr, rect, color.ToBgra32());
        }
        else
        {
            if (rect.Height >= 64
                && (long)rect.Width * rect.Height >= 131_072
                && Environment.ProcessorCount > 1)
            {
                nint baseAddr = (nint)basePtr;
                int stride = _stridePixels;
                int rectX = rect.X;
                int rectY = rect.Y;
                int rectW = rect.Width;
                int rectH = rect.Height;
                byte r = color.Red;
                byte g = color.Green;
                byte b = color.Blue;
                byte a = color.Alpha;
                const int stripeRows = 32;
                int stripeCount = (rectH + stripeRows - 1) / stripeRows;

                Parallel.For(0, stripeCount, stripe =>
                {
                    int y0 = rectY + (stripe * stripeRows);
                    int y1 = Math.Min(rectY + rectH, y0 + stripeRows);
                    uint* ptr = (uint*)baseAddr;
                    for (int y = y0; y < y1; y++)
                    {
                        _blender.BlendSpanSolid(ptr + (y * stride) + rectX, rectW, r, g, b, a);
                    }
                });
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
    }

    private void FillOpaqueRectCore(uint* basePtr, SurfaceRect rect, uint bgra)
    {
        if (rect.Height >= 64
            && (long)rect.Width * rect.Height >= 262_144
            && Environment.ProcessorCount > 1)
        {
            nint baseAddr = (nint)basePtr;
            int stride = _stridePixels;
            int rectX = rect.X;
            int rectY = rect.Y;
            int rectW = rect.Width;
            int rectH = rect.Height;
            const int stripeRows = 64;
            int stripeCount = (rectH + stripeRows - 1) / stripeRows;

            Parallel.For(0, stripeCount, stripe =>
            {
                int y0 = rectY + (stripe * stripeRows);
                int y1 = Math.Min(rectY + rectH, y0 + stripeRows);
                uint* ptr = (uint*)baseAddr;
                for (int y = y0; y < y1; y++)
                {
                    _blender.FillSpanOpaque(ptr + (y * stride) + rectX, rectW, bgra);
                }
            });
            return;
        }

        for (int y = rect.Y; y < rect.Bottom; y++)
        {
            _blender.FillSpanOpaque(basePtr + (y * _stridePixels) + rect.X, rect.Width, bgra);
        }
    }
}
