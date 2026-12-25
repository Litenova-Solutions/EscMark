using System.Buffers;
using System.Runtime.CompilerServices;
using EscMark.Linux.Abstractions;
using EscMark.Linux.Abstractions.Rendering;
using EscMark.Linux.Interop;
using EscMark.Workbench.Abstractions.Views.Chrome;

namespace EscMark.Linux.Typography;

/// <summary>
/// Shelf-packed glyph, rounded-corner mask, and SDF icon texture cache backed by an <see cref="IRenderTarget"/>.
/// Supports instant single-upload construction from an off-thread <see cref="PrebakedAtlas"/>.
/// </summary>
internal sealed unsafe class GlyphAtlas : IDisposable
{
    private const int AtlasWidth = PrebakedAtlas.AtlasWidth;
    private const int AtlasHeight = PrebakedAtlas.AtlasHeight;

    private readonly IRenderTarget _renderTarget;
    private readonly FontSet _fonts;
    private readonly ShelfPacker _packer;
    private readonly GlyphEntry[] _asciiCache;
    private readonly byte[] _asciiCached;
    private readonly Dictionary<ulong, GlyphEntry> _cache;
    private readonly GlyphEntry[] _icons;
    private uint[] _uploadBuffer = new uint[128 * 128];
    private bool _disposed;

    /// <summary>
    /// Creates an atlas texture on <paramref name="renderTarget"/>, baking corners, icons, and ASCII glyphs in a single upload.
    /// </summary>
    public GlyphAtlas(
        IRenderTarget renderTarget,
        FontSet fonts,
        ISdfIconRasterizer? iconRasterizer = null,
        CornerMaskRasterizer? cornerRasterizer = null)
        : this(renderTarget, PrebakedAtlas.BakeForFonts(fonts, iconRasterizer, cornerRasterizer))
    {
    }

    /// <summary>
    /// Creates an atlas texture on <paramref name="renderTarget"/> from an already CPU-baked <see cref="PrebakedAtlas"/>
    /// using a single sub-rectangle upload.
    /// </summary>
    public GlyphAtlas(IRenderTarget renderTarget, PrebakedAtlas prebaked)
    {
        ArgumentNullException.ThrowIfNull(renderTarget);
        ArgumentNullException.ThrowIfNull(prebaked);
        _renderTarget = renderTarget;
        _fonts = prebaked.Fonts;
        _packer = prebaked.Packer;
        _asciiCache = prebaked.AsciiCache;
        _asciiCached = prebaked.AsciiCached;
        _cache = prebaked.Cache;
        _icons = prebaked.Icons;
        IslandCornerFill = prebaked.IslandCornerFill;
        IslandCornerStroke = prebaked.IslandCornerStroke;
        PillCornerFill = prebaked.PillCornerFill;
        PillCornerStroke = prebaked.PillCornerStroke;

        Texture = _renderTarget.CreateAtlasTexture(AtlasWidth, AtlasHeight);
        if (Texture == 0)
        {
            throw new InvalidOperationException("Failed to create glyph atlas texture.");
        }

        uint[]? staging = prebaked.DetachStagingPixels();
        if (staging is not null)
        {
            try
            {
                if (prebaked.StagingMaxY > 0)
                {
                    int uploadH = Math.Min(AtlasHeight, prebaked.StagingMaxY + 1);
                    _renderTarget.UpdateAtlasTexture(Texture, 0, 0, AtlasWidth, uploadH, staging.AsSpan(0, AtlasWidth * uploadH));
                }
            }
            finally
            {
                ArrayPool<uint>.Shared.Return(staging);
            }
        }
    }

    /// <summary>Underlying render target texture handle.</summary>
    public nint Texture { get; private set; }

    /// <summary>Atlas texture width in pixels.</summary>
    public int Width => AtlasWidth;

    /// <summary>Atlas texture height in pixels.</summary>
    public int Height => AtlasHeight;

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
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public GlyphEntry GetIcon(ChromeIcon icon) => _icons[(int)icon];

    /// <summary>Looks up or rasterizes <paramref name="codePoint"/> in <paramref name="variant"/>, using an O(1) flat ASCII cache.</summary>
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
            _renderTarget.DestroyTexture(Texture);
            Texture = 0;
        }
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
        fixed (uint* dstBase = _uploadBuffer)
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
    }

    private GlyphEntry UploadRegion(int x, int y, int width, int height, int bearingX, int bearingY)
    {
        _renderTarget.UpdateAtlasTexture(Texture, x, y, width, height, _uploadBuffer.AsSpan(0, width * height));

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
}
