using System.Buffers;
using EscMark.Linux.Abstractions;
using EscMark.Linux.Interop;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Chrome;

namespace EscMark.Linux.Typography;

/// <summary>
/// Off-thread CPU-baked atlas staging buffer containing corner masks, SDF icons, and prewarmed ASCII glyphs,
/// ready for a single <c>SDL_UpdateTexture</c> upload as soon as the SDL renderer is created.
/// </summary>
internal sealed unsafe class PrebakedAtlas : IDisposable
{
    public const int AtlasWidth = 1024;
    public const int AtlasHeight = 512;

    private uint[]? _stagingPixels;
    private bool _disposed;

    private PrebakedAtlas(
        FontSet fonts,
        ShelfPacker packer,
        GlyphEntry[] asciiCache,
        byte[] asciiCached,
        Dictionary<ulong, GlyphEntry> cache,
        GlyphEntry[] icons,
        GlyphEntry islandCornerFill,
        GlyphEntry islandCornerStroke,
        GlyphEntry pillCornerFill,
        GlyphEntry pillCornerStroke,
        uint[] stagingPixels,
        int stagingMaxY)
    {
        Fonts = fonts;
        Packer = packer;
        AsciiCache = asciiCache;
        AsciiCached = asciiCached;
        Cache = cache;
        Icons = icons;
        IslandCornerFill = islandCornerFill;
        IslandCornerStroke = islandCornerStroke;
        PillCornerFill = pillCornerFill;
        PillCornerStroke = pillCornerStroke;
        _stagingPixels = stagingPixels;
        StagingMaxY = stagingMaxY;
    }

    public FontSet Fonts { get; }
    public ShelfPacker Packer { get; }
    public GlyphEntry[] AsciiCache { get; }
    public byte[] AsciiCached { get; }
    public Dictionary<ulong, GlyphEntry> Cache { get; }
    public GlyphEntry[] Icons { get; }
    public GlyphEntry IslandCornerFill { get; }
    public GlyphEntry IslandCornerStroke { get; }
    public GlyphEntry PillCornerFill { get; }
    public GlyphEntry PillCornerStroke { get; }
    public int StagingMaxY { get; }

    public uint[]? DetachStagingPixels()
    {
        uint[]? pixels = _stagingPixels;
        _stagingPixels = null;
        return pixels;
    }

    /// <summary>
    /// Creates a <see cref="FontSet"/> and rasterizes all initial corner masks, SDF icons, and ASCII glyphs into a pooled CPU staging buffer.
    /// Safe to execute on a background thread concurrently with SDL2 initialization.
    /// </summary>
    public static PrebakedAtlas Bake(
        string fontFamily,
        int pixelSize,
        ISdfIconRasterizer? iconRasterizer = null,
        CornerMaskRasterizer? cornerRasterizer = null)
    {
        FontSet fonts = new(fontFamily, pixelSize, new FontconfigResolver());
        try
        {
            return BakeForFonts(fonts, iconRasterizer, cornerRasterizer);
        }
        catch
        {
            fonts.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Rasterizes all initial corner masks, SDF icons, and ASCII glyphs for an existing <paramref name="fonts"/> into a pooled CPU staging buffer.
    /// </summary>
    public static PrebakedAtlas BakeForFonts(
        FontSet fonts,
        ISdfIconRasterizer? iconRasterizer = null,
        CornerMaskRasterizer? cornerRasterizer = null)
    {
        ISdfIconRasterizer iconsRaster = iconRasterizer ?? new SdfIconRasterizer();
        CornerMaskRasterizer cornersRaster = cornerRasterizer ?? new CornerMaskRasterizer();

        ShelfPacker packer = new(AtlasWidth, AtlasHeight, padding: 1);
        int variantCount = Enum.GetValues<FontStyleVariant>().Length;
        GlyphEntry[] asciiCache = new GlyphEntry[variantCount * 128];
        byte[] asciiCached = new byte[variantCount * 128];
        Dictionary<ulong, GlyphEntry> cache = new(256);
        GlyphEntry[] icons = new GlyphEntry[Enum.GetValues<ChromeIcon>().Length];
        uint[] scratch = new uint[128 * 128];
        uint[] staging = ArrayPool<uint>.Shared.Rent(AtlasWidth * AtlasHeight);
        staging.AsSpan(0, AtlasWidth * AtlasHeight).Clear();
        int maxY = 0;

        try
        {
            GlyphEntry islandFill = BakeCorner(cornersRaster, packer, staging, ref scratch, ref maxY, 8, strokeOnly: false);
            GlyphEntry islandStroke = BakeCorner(cornersRaster, packer, staging, ref scratch, ref maxY, 8, strokeOnly: true);
            GlyphEntry pillFill = BakeCorner(cornersRaster, packer, staging, ref scratch, ref maxY, 5, strokeOnly: false);
            GlyphEntry pillStroke = BakeCorner(cornersRaster, packer, staging, ref scratch, ref maxY, 5, strokeOnly: true);

            int iconSize = WorkbenchMetrics.ComputeIconSizePx(fonts.CellHeightPx);
            EnsureCapacity(ref scratch, iconSize * iconSize);
            for (int i = 0; i < icons.Length; i++)
            {
                if (!packer.TryAllocate(iconSize, iconSize, out int x, out int y))
                {
                    continue;
                }

                iconsRaster.Rasterize((ChromeIcon)i, iconSize, scratch);
                icons[i] = CopyToStaging(staging, scratch, x, y, iconSize, iconSize, 0, 0, ref maxY);
            }

            for (uint ch = 33; ch <= 126; ch++)
            {
                BakeAsciiGlyph(fonts, packer, staging, ref scratch, ref maxY, asciiCache, asciiCached, cache, FontStyleVariant.Regular, ch);
                BakeAsciiGlyph(fonts, packer, staging, ref scratch, ref maxY, asciiCache, asciiCached, cache, FontStyleVariant.Bold, ch);
            }

            for (uint ch = '0'; ch <= '9'; ch++)
            {
                BakeAsciiGlyph(fonts, packer, staging, ref scratch, ref maxY, asciiCache, asciiCached, cache, FontStyleVariant.Gutter, ch);
            }

            return new PrebakedAtlas(
                fonts,
                packer,
                asciiCache,
                asciiCached,
                cache,
                icons,
                islandFill,
                islandStroke,
                pillFill,
                pillStroke,
                staging,
                maxY);
        }
        catch
        {
            ArrayPool<uint>.Shared.Return(staging);
            throw;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_stagingPixels is { } pixels)
        {
            _stagingPixels = null;
            ArrayPool<uint>.Shared.Return(pixels);
        }

        Fonts.Dispose();
    }

    private static GlyphEntry BakeCorner(
        CornerMaskRasterizer rasterizer,
        ShelfPacker packer,
        uint[] staging,
        ref uint[] scratch,
        ref int maxY,
        int radius,
        bool strokeOnly)
    {
        EnsureCapacity(ref scratch, radius * radius);
        if (!packer.TryAllocate(radius, radius, out int x, out int y))
        {
            return default;
        }

        rasterizer.Rasterize(radius, strokeOnly, scratch);
        return CopyToStaging(staging, scratch, x, y, radius, radius, 0, 0, ref maxY);
    }

    private static void BakeAsciiGlyph(
        FontSet fonts,
        ShelfPacker packer,
        uint[] staging,
        ref uint[] scratch,
        ref int maxY,
        GlyphEntry[] asciiCache,
        byte[] asciiCached,
        Dictionary<ulong, GlyphEntry> cache,
        FontStyleVariant variant,
        uint codePoint)
    {
        ulong key = ((ulong)variant << 32) | codePoint;
        GlyphEntry entry;
        if (!fonts.TryResolveGlyph(variant, codePoint, out nint face, out uint glyphIndex)
            || FreeTypeBindings.LoadGlyph(face, glyphIndex, FreeTypeBindings.LoadRender | FreeTypeBindings.LoadTargetLight) != 0)
        {
            entry = default;
            cache[key] = entry;
        }
        else
        {
            FreeTypeBindings.ReadGlyphBitmap(face, out FreeTypeBindings.FtBitmap bitmap, out int left, out int top, out _);
            int width = (int)bitmap.Width;
            int height = (int)bitmap.Rows;
            if (width <= 0 || height <= 0 || bitmap.Buffer is null)
            {
                entry = new GlyphEntry(0, 0, 0, 0, 0, 0, left, top);
                cache[key] = entry;
            }
            else if (!packer.TryAllocate(width, height, out int x, out int y))
            {
                entry = default;
                cache[key] = entry;
            }
            else
            {
                EnsureCapacity(ref scratch, width * height);
                int pitch = bitmap.Pitch;
                byte* srcBase = bitmap.Buffer;
                fixed (uint* dstBase = scratch)
                {
                    for (int row = 0; row < height; row++)
                    {
                        byte* srcRow = pitch >= 0
                            ? srcBase + (row * pitch)
                            : srcBase + ((height - 1 - row) * -pitch);
                        uint* dstRow = dstBase + (row * width);
                        for (int col = 0; col < width; col++)
                        {
                            dstRow[col] = ((uint)srcRow[col] << 24) | 0x00FFFFFFu;
                        }
                    }
                }

                entry = CopyToStaging(staging, scratch, x, y, width, height, left, top, ref maxY);
                cache[key] = entry;
            }
        }

        int idx = ((int)variant << 7) | (int)codePoint;
        asciiCache[idx] = entry;
        asciiCached[idx] = 1;
    }

    private static GlyphEntry CopyToStaging(
        uint[] staging,
        uint[] scratch,
        int x,
        int y,
        int width,
        int height,
        int bearingX,
        int bearingY,
        ref int maxY)
    {
        for (int row = 0; row < height; row++)
        {
            scratch.AsSpan(row * width, width).CopyTo(staging.AsSpan(((y + row) * AtlasWidth) + x, width));
        }

        int bottom = y + height;
        if (bottom > maxY)
        {
            maxY = bottom;
        }

        const float invW = 1f / AtlasWidth;
        const float invH = 1f / AtlasHeight;
        return new GlyphEntry(
            x * invW,
            y * invH,
            (x + width) * invW,
            (y + height) * invH,
            width,
            height,
            bearingX,
            bearingY);
    }

    private static void EnsureCapacity(ref uint[] buffer, int needed)
    {
        if (buffer.Length < needed)
        {
            buffer = new uint[Math.Max(needed, buffer.Length * 2)];
        }
    }
}
