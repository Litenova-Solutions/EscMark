using System.Runtime.CompilerServices;
using EscMark.Linux.Abstractions;
using EscMark.Linux.Interop;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Linux.Typography;

/// <summary>
/// Shelf-packed GPU <c>SDL_Texture</c> glyph, rounded-corner mask, and SDF icon cache with zero per-frame allocations.
/// </summary>
internal sealed unsafe class GlyphAtlas : IDisposable
{
    private const int AtlasSize = 2048;

    private readonly FontSet _fonts;
    private readonly ISdfIconRasterizer _iconRasterizer;
    private readonly CornerMaskRasterizer _cornerRasterizer;
    private readonly ShelfPacker _packer = new(AtlasSize, padding: 1);
    private readonly GlyphEntry[] _asciiCache = new GlyphEntry[Enum.GetValues<FontStyleVariant>().Length * 128];
    private readonly byte[] _asciiCached = new byte[Enum.GetValues<FontStyleVariant>().Length * 128];
    private readonly Dictionary<ulong, GlyphEntry> _cache = new(256);
    private readonly GlyphEntry[] _icons = new GlyphEntry[Enum.GetValues<ChromeIcon>().Length];
    private uint[] _uploadBuffer = new uint[128 * 128];
    private bool _disposed;

    /// <summary>
    /// Creates an atlas texture on <paramref name="renderer"/>, bakes anti-aliased rounded corner masks and icons, and pre-warms ASCII glyphs.
    /// </summary>
    /// <param name="renderer">Native SDL2 renderer handle.</param>
    /// <param name="fonts">Loaded FreeType font set.</param>
    /// <param name="iconRasterizer">Optional SDF icon rasterizer collaborator.</param>
    /// <param name="cornerRasterizer">Optional corner mask rasterizer collaborator.</param>
    public GlyphAtlas(
        nint renderer,
        FontSet fonts,
        ISdfIconRasterizer? iconRasterizer = null,
        CornerMaskRasterizer? cornerRasterizer = null)
    {
        ArgumentNullException.ThrowIfNull(fonts);
        _fonts = fonts;
        _iconRasterizer = iconRasterizer ?? new SdfIconRasterizer();
        _cornerRasterizer = cornerRasterizer ?? new CornerMaskRasterizer();

        Texture = SdlBindings.CreateTexture(
            renderer,
            SdlBindings.PixelFormatArgb8888,
            SdlBindings.TextureAccessStatic,
            AtlasSize,
            AtlasSize);

        if (Texture == 0)
        {
            throw new InvalidOperationException("Failed to create SDL glyph atlas texture.");
        }

        SdlBindings.SetTextureBlendMode(Texture, SdlBindings.BlendModeBlend);

        IslandCornerFill = BakeCornerMask(radius: 8, strokeOnly: false);
        IslandCornerStroke = BakeCornerMask(radius: 8, strokeOnly: true);
        PillCornerFill = BakeCornerMask(radius: 5, strokeOnly: false);
        PillCornerStroke = BakeCornerMask(radius: 5, strokeOnly: true);
        BakeAllIcons(WorkbenchMetrics.ComputeIconSizePx(fonts.CellHeightPx));
        PrewarmAscii();
    }

    /// <summary>Underlying SDL GPU texture handle.</summary>
    public nint Texture { get; private set; }

    /// <summary>Associated font faces and cell metrics.</summary>
    public FontSet Fonts => _fonts;

    /// <summary>Top-left 8px anti-aliased rounded corner fill mask for floating islands.</summary>
    public GlyphEntry IslandCornerFill { get; }

    /// <summary>Top-left 8px anti-aliased 1px rounded corner stroke mask for floating islands.</summary>
    public GlyphEntry IslandCornerStroke { get; }

    /// <summary>Top-left 5px anti-aliased rounded corner fill mask for pills and buttons.</summary>
    public GlyphEntry PillCornerFill { get; }

    /// <summary>Top-left 5px anti-aliased 1px rounded corner stroke mask for pills and dropdowns.</summary>
    public GlyphEntry PillCornerStroke { get; }

    /// <summary>Returns the pre-baked anti-aliased SDF icon quad for <paramref name="icon"/>.</summary>
    /// <param name="icon">Icon identifier.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public GlyphEntry GetIcon(ChromeIcon icon) => _icons[(int)icon];

    /// <summary>
    /// Looks up or rasterizes <paramref name="codePoint"/> in <paramref name="variant"/>, using an O(1) flat ASCII cache.
    /// </summary>
    /// <param name="variant">Font face variant.</param>
    /// <param name="codePoint">Unicode scalar value to look up.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public GlyphEntry GetOrRasterize(FontStyleVariant variant, uint codePoint)
    {
        if (codePoint < 128u)
        {
            int idx = ((int)variant << 7) | (int)codePoint;
            if (_asciiCached[idx] != 0)
            {
                return _asciiCache[idx];
            }

            GlyphEntry entry = RasterizeAndCache(((ulong)variant << 32) | codePoint, variant, codePoint);
            _asciiCache[idx] = entry;
            _asciiCached[idx] = 1;
            return entry;
        }

        ulong key = ((ulong)variant << 32) | codePoint;
        return _cache.TryGetValue(key, out GlyphEntry cached)
            ? cached
            : RasterizeAndCache(key, variant, codePoint);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (Texture != 0)
        {
            SdlBindings.DestroyTexture(Texture);
            Texture = 0;
        }
    }

    private void PrewarmAscii()
    {
        for (uint ch = 33; ch <= 126; ch++)
        {
            GetOrRasterize(FontStyleVariant.Regular, ch);
            GetOrRasterize(FontStyleVariant.Bold, ch);
        }

        for (uint ch = '0'; ch <= '9'; ch++)
        {
            GetOrRasterize(FontStyleVariant.Gutter, ch);
        }
    }

    private void BakeAllIcons(int iconSize)
    {
        EnsureUploadCapacity(iconSize * iconSize);
        for (int i = 0; i < _icons.Length; i++)
        {
            if (!_packer.TryAllocate(iconSize, iconSize, out int x, out int y))
            {
                continue;
            }

            _iconRasterizer.Rasterize((ChromeIcon)i, iconSize, _uploadBuffer);
            _icons[i] = UploadRegion(x, y, iconSize, iconSize, bearingX: 0, bearingY: 0);
        }
    }

    private GlyphEntry BakeCornerMask(int radius, bool strokeOnly)
    {
        EnsureUploadCapacity(radius * radius);
        if (!_packer.TryAllocate(radius, radius, out int x, out int y))
        {
            return default;
        }

        _cornerRasterizer.Rasterize(radius, strokeOnly, _uploadBuffer);
        return UploadRegion(x, y, radius, radius, bearingX: 0, bearingY: 0);
    }

    private GlyphEntry RasterizeAndCache(ulong key, FontStyleVariant variant, uint codePoint)
    {
        if (!_fonts.TryResolveGlyph(variant, codePoint, out nint face, out uint glyphIndex)
            || FreeTypeBindings.LoadGlyph(face, glyphIndex, FreeTypeBindings.LoadRender | FreeTypeBindings.LoadTargetLight) != 0)
        {
            _cache[key] = default;
            return default;
        }

        FreeTypeBindings.ReadGlyphBitmap(face, out FreeTypeBindings.FtBitmap bitmap, out int left, out int top, out _);
        int width = (int)bitmap.Width;
        int height = (int)bitmap.Rows;

        if (width <= 0 || height <= 0 || bitmap.Buffer is null)
        {
            GlyphEntry blank = new(0, 0, 0, 0, 0, 0, left, top);
            _cache[key] = blank;
            return blank;
        }

        if (!_packer.TryAllocate(width, height, out int x, out int y))
        {
            _cache[key] = default;
            return default;
        }

        EnsureUploadCapacity(width * height);
        CopyBitmapToUploadBuffer(bitmap, width, height);
        GlyphEntry entry = UploadRegion(x, y, width, height, left, top);
        _cache[key] = entry;
        return entry;
    }

    private void EnsureUploadCapacity(int pixelCount)
    {
        if (_uploadBuffer.Length < pixelCount)
        {
            _uploadBuffer = new uint[Math.Max(pixelCount, _uploadBuffer.Length * 2)];
        }
    }

    private void CopyBitmapToUploadBuffer(FreeTypeBindings.FtBitmap bitmap, int width, int height)
    {
        int pitch = bitmap.Pitch;
        byte* srcBase = bitmap.Buffer;
        for (int row = 0; row < height; row++)
        {
            byte* srcRow = pitch >= 0
                ? srcBase + (row * pitch)
                : srcBase + ((height - 1 - row) * -pitch);
            int dstOffset = row * width;

            for (int col = 0; col < width; col++)
            {
                _uploadBuffer[dstOffset + col] = ((uint)srcRow[col] << 24) | 0x00FFFFFFu;
            }
        }
    }

    private GlyphEntry UploadRegion(int x, int y, int width, int height, int bearingX, int bearingY)
    {
        SdlBindings.SdlRect destRect = new() { X = x, Y = y, W = width, H = height };
        fixed (uint* pixelsPtr = _uploadBuffer)
        {
            SdlBindings.UpdateTexture(Texture, &destRect, pixelsPtr, width * 4);
        }

        float inv = 1f / AtlasSize;
        return new GlyphEntry(
            x * inv,
            y * inv,
            (x + width) * inv,
            (y + height) * inv,
            width,
            height,
            bearingX,
            bearingY);
    }
}
