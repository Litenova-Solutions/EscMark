using EscMark.Linux.Interop;

namespace EscMark.Linux.Typography;

/// <summary>
/// Resolves and loads Regular, Bold, Italic, BoldItalic, smaller Gutter, heading, and symbol fallback FreeType faces.
/// Uses a disk font-path cache to bypass Fontconfig on warm startups and lazily opens secondary faces on first use.
/// </summary>
internal sealed class FontSet : IDisposable
{
    private const float Heading1Scale = 1.60f;
    private const float Heading2Scale = 1.35f;
    private const float Heading3Scale = 1.15f;

    private readonly nint _ftLibrary;
    private readonly nint[] _faces = new nint[Enum.GetValues<FontStyleVariant>().Length];
    private readonly string[] _facePaths = new string[Enum.GetValues<FontStyleVariant>().Length];
    private readonly int[] _facePixelSizes = new int[Enum.GetValues<FontStyleVariant>().Length];
    private readonly HeadingMetrics[] _headingMetrics = new HeadingMetrics[3];
    private readonly string? _fallbackPath;
    private nint _fallbackFace;
    private bool _fallbackAttempted;
    private bool _disposed;

    /// <summary>
    /// Initializes FreeType, resolves font paths via cache or Fontconfig, loads primary faces, and computes metrics.
    /// </summary>
    /// <param name="fontFamily">Requested monospace font family name.</param>
    /// <param name="pixelSize">Base body pixel height.</param>
    /// <param name="fontconfig">Optional Fontconfig resolver collaborator.</param>
    public FontSet(string fontFamily, int pixelSize, FontconfigResolver? fontconfig = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fontFamily);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelSize);

        if (FreeTypeBindings.InitFreeType(out _ftLibrary) != 0)
        {
            throw new InvalidOperationException("Failed to initialize FreeType.");
        }

        FamilyName = fontFamily;
        PixelSize = pixelSize;

        FontPathCache.ResolvedFontPaths resolved = ResolvePaths(fontFamily, fontconfig);
        _fallbackPath = resolved.Fallback is not null && !resolved.Fallback.Equals(resolved.Regular, StringComparison.Ordinal)
            ? resolved.Fallback
            : null;

        ConfigureFaceSpecs(resolved, pixelSize);
        LoadPrimaryFacesAndMetrics();
    }

    /// <summary>Resolved monospace font family name.</summary>
    public string FamilyName { get; }

    /// <summary>Physical pixel height loaded into FreeType for body text.</summary>
    public int PixelSize { get; }

    /// <summary>Monospace body character cell width in physical pixels.</summary>
    public int CellWidthPx { get; private set; }

    /// <summary>Monospace body line height in physical pixels.</summary>
    public int CellHeightPx { get; private set; }

    /// <summary>Body baseline offset from the top of the character cell in physical pixels.</summary>
    public int AscenderPx { get; private set; }

    /// <summary>Smaller gutter digit cell width in physical pixels.</summary>
    public int GutterCellWidthPx { get; private set; }

    /// <summary>Smaller gutter baseline offset from the top of the line cell in physical pixels.</summary>
    public int GutterBaselineOffsetPx { get; private set; }

    /// <summary>Returns precomputed metrics for heading level 1, 2, or 3.</summary>
    /// <param name="headingLevel">Heading level in the range 1 to 3.</param>
    public HeadingMetrics GetHeadingMetrics(int headingLevel)
        => headingLevel is >= 1 and <= 3
            ? _headingMetrics[headingLevel - 1]
            : new HeadingMetrics(CellWidthPx, AscenderPx, CellHeightPx, 1f);

    /// <summary>
    /// Selects the face and glyph index capable of rendering <paramref name="codePoint"/>, lazily opening secondary faces and falling back cleanly if missing.
    /// </summary>
    /// <param name="variant">Preferred face variant.</param>
    /// <param name="codePoint">Unicode scalar value to resolve.</param>
    /// <param name="face">Resolved native FreeType face handle.</param>
    /// <param name="glyphIndex">Resolved glyph index inside <paramref name="face"/>.</param>
    public bool TryResolveGlyph(FontStyleVariant variant, uint codePoint, out nint face, out uint glyphIndex)
    {
        nint primary = GetOrLoadFace(variant);
        uint idx = FreeTypeBindings.GetCharIndex(primary, codePoint);
        if (idx != 0)
        {
            face = primary;
            glyphIndex = idx;
            return true;
        }

        if (variant != FontStyleVariant.Regular)
        {
            nint regular = GetOrLoadFace(FontStyleVariant.Regular);
            idx = FreeTypeBindings.GetCharIndex(regular, codePoint);
            if (idx != 0)
            {
                face = regular;
                glyphIndex = idx;
                return true;
            }
        }

        nint fallback = GetOrLoadFallbackFace();
        if (fallback != 0)
        {
            idx = FreeTypeBindings.GetCharIndex(fallback, codePoint);
            if (idx != 0)
            {
                face = fallback;
                glyphIndex = idx;
                return true;
            }
        }

        face = primary;
        glyphIndex = 0;
        return false;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        for (int i = 0; i < _faces.Length; i++)
        {
            if (_faces[i] != 0)
            {
                FreeTypeBindings.DoneFace(_faces[i]);
                _faces[i] = 0;
            }
        }

        if (_fallbackFace != 0)
        {
            FreeTypeBindings.DoneFace(_fallbackFace);
            _fallbackFace = 0;
        }

        if (_ftLibrary != 0)
        {
            FreeTypeBindings.DoneFreeType(_ftLibrary);
        }
    }

    private static FontPathCache.ResolvedFontPaths ResolvePaths(string fontFamily, FontconfigResolver? fontconfig)
    {
        FontPathCache cache = new();
        if (cache.TryLoad(fontFamily, out FontPathCache.ResolvedFontPaths cached))
        {
            return cached;
        }

        FontconfigResolver resolver = fontconfig ?? new FontconfigResolver();
        resolver.Initialize();

        string regularPath = resolver.ResolveFontFile($"{fontFamily}:style=Regular")
            ?? resolver.ResolveFontFile("monospace:style=Regular")
            ?? throw new InvalidOperationException($"Could not resolve monospace font '{fontFamily}'.");

        string boldPath = resolver.ResolveFontFile($"{fontFamily}:style=Bold") ?? regularPath;
        string italicPath = resolver.ResolveFontFile($"{fontFamily}:style=Italic") ?? regularPath;
        string boldItalicPath = resolver.ResolveFontFile($"{fontFamily}:style=Bold Italic") ?? boldPath;
        string? fallbackPath = resolver.ResolveFontFile("DejaVu Sans Mono:style=Regular");

        FontPathCache.ResolvedFontPaths resolved = new(regularPath, boldPath, italicPath, boldItalicPath, fallbackPath);
        cache.Save(fontFamily, in resolved);
        return resolved;
    }

    private void ConfigureFaceSpecs(in FontPathCache.ResolvedFontPaths paths, int pixelSize)
    {
        int gutterPixelSize = Math.Max(9, (int)MathF.Round(pixelSize * 0.80f));
        int h1PixelSize = Math.Max(pixelSize + 4, (int)MathF.Round(pixelSize * Heading1Scale));
        int h2PixelSize = Math.Max(pixelSize + 2, (int)MathF.Round(pixelSize * Heading2Scale));
        int h3PixelSize = Math.Max(pixelSize + 1, (int)MathF.Round(pixelSize * Heading3Scale));

        SetSpec(FontStyleVariant.Regular, paths.Regular, pixelSize);
        SetSpec(FontStyleVariant.Bold, paths.Bold, pixelSize);
        SetSpec(FontStyleVariant.Italic, paths.Italic, pixelSize);
        SetSpec(FontStyleVariant.BoldItalic, paths.BoldItalic, pixelSize);
        SetSpec(FontStyleVariant.Gutter, paths.Regular, gutterPixelSize);
        SetSpec(FontStyleVariant.Heading1, paths.Bold, h1PixelSize);
        SetSpec(FontStyleVariant.Heading2, paths.Bold, h2PixelSize);
        SetSpec(FontStyleVariant.Heading3, paths.Bold, h3PixelSize);
    }

    private void SetSpec(FontStyleVariant variant, string path, int pixelSize)
    {
        int idx = (int)variant;
        _facePaths[idx] = path;
        _facePixelSizes[idx] = pixelSize;
    }

    private void LoadPrimaryFacesAndMetrics()
    {
        nint regular = GetOrLoadFace(FontStyleVariant.Regular);
        nint bold = GetOrLoadFace(FontStyleVariant.Bold);

        // Measure Regular metrics
        FreeTypeBindings.ReadSizeMetrics(regular, out int asc, out int desc, out int height, out int maxAdv);
        CellWidthPx = Math.Max(6, MeasureAdvance(regular, 'M', maxAdv));
        AscenderPx = Math.Max(1, asc + 3);
        CellHeightPx = Math.Max(asc + desc + 5, height + 4);

        // Measure Gutter metrics temporarily on Regular face (avoids opening an extra face during metrics setup)
        FreeTypeBindings.SetPixelSizes(regular, 0, (uint)_facePixelSizes[(int)FontStyleVariant.Gutter]);
        FreeTypeBindings.ReadSizeMetrics(regular, out int gAsc, out int gDesc, out _, out int gMaxAdv);
        GutterCellWidthPx = Math.Max(5, MeasureAdvance(regular, '0', gMaxAdv));
        int gutterVisualH = Math.Max(1, gAsc + gDesc);
        GutterBaselineOffsetPx = ((CellHeightPx - gutterVisualH) / 2) + gAsc;
        FreeTypeBindings.SetPixelSizes(regular, 0, (uint)_facePixelSizes[(int)FontStyleVariant.Regular]);

        // Measure Heading 1..3 metrics temporarily on Bold face (restoring Bold pixel size afterward)
        _headingMetrics[0] = MeasureHeadingAtSize(bold, _facePixelSizes[(int)FontStyleVariant.Heading1], Heading1Scale);
        _headingMetrics[1] = MeasureHeadingAtSize(bold, _facePixelSizes[(int)FontStyleVariant.Heading2], Heading2Scale);
        _headingMetrics[2] = MeasureHeadingAtSize(bold, _facePixelSizes[(int)FontStyleVariant.Heading3], Heading3Scale);
        FreeTypeBindings.SetPixelSizes(bold, 0, (uint)_facePixelSizes[(int)FontStyleVariant.Bold]);
    }

    private nint GetOrLoadFace(FontStyleVariant variant)
    {
        int idx = (int)variant;
        nint face = _faces[idx];
        if (face != 0)
        {
            return face;
        }

        face = LoadFace(_facePaths[idx], _facePixelSizes[idx]);
        _faces[idx] = face;
        return face;
    }

    private nint GetOrLoadFallbackFace()
    {
        if (!_fallbackAttempted)
        {
            _fallbackAttempted = true;
            if (_fallbackPath is not null)
            {
                _fallbackFace = LoadFace(_fallbackPath, PixelSize);
            }
        }

        return _fallbackFace;
    }

    private nint LoadFace(string path, int pixelSize)
    {
        if (FreeTypeBindings.NewFace(_ftLibrary, path, 0, out nint face) != 0)
        {
            throw new InvalidOperationException($"FreeType failed to load font '{path}'.");
        }

        FreeTypeBindings.SetPixelSizes(face, 0, (uint)pixelSize);
        return face;
    }

    private HeadingMetrics MeasureHeadingAtSize(nint boldFace, int pixelSize, float scale)
    {
        FreeTypeBindings.SetPixelSizes(boldFace, 0, (uint)pixelSize);
        FreeTypeBindings.ReadSizeMetrics(boldFace, out int asc, out int desc, out int height, out int maxAdv);
        int cellWidth = Math.Max(CellWidthPx, MeasureAdvance(boldFace, 'M', maxAdv));
        int ascender = Math.Max(AscenderPx, asc + 3);
        int lineHeight = Math.Max(CellHeightPx, Math.Max(asc + desc + 5, height + 4));
        return new HeadingMetrics(cellWidth, ascender, lineHeight, scale);
    }

    private static int MeasureAdvance(nint face, uint ch, int fallback)
    {
        if (FreeTypeBindings.LoadChar(face, ch, FreeTypeBindings.LoadDefault | FreeTypeBindings.LoadTargetLight) == 0)
        {
            FreeTypeBindings.ReadGlyphBitmap(face, out _, out _, out _, out int adv);
            if (adv > 0)
            {
                return adv;
            }
        }

        return fallback;
    }
}
