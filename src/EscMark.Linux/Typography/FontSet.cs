using EscMark.Linux.Interop;

namespace EscMark.Linux.Typography;

/// <summary>
/// Resolves and loads Regular, Bold, Italic, BoldItalic, smaller Gutter, heading, and symbol fallback FreeType faces.
/// </summary>
internal sealed class FontSet : IDisposable
{
    private const float Heading1Scale = 1.60f;
    private const float Heading2Scale = 1.35f;
    private const float Heading3Scale = 1.15f;

    private readonly FontconfigResolver _fontconfig;
    private readonly nint _ftLibrary;
    private readonly nint[] _faces = new nint[Enum.GetValues<FontStyleVariant>().Length];
    private readonly HeadingMetrics[] _headingMetrics = new HeadingMetrics[3];
    private readonly nint _fallbackFace;
    private bool _disposed;

    /// <summary>
    /// Initializes FreeType and Fontconfig and loads the monospace font family at <paramref name="pixelSize"/>.
    /// </summary>
    /// <param name="fontFamily">Requested monospace font family name.</param>
    /// <param name="pixelSize">Base body pixel height.</param>
    /// <param name="fontconfig">Optional Fontconfig resolver collaborator.</param>
    public FontSet(string fontFamily, int pixelSize, FontconfigResolver? fontconfig = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fontFamily);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelSize);

        _fontconfig = fontconfig ?? new FontconfigResolver();
        _fontconfig.Initialize();
        if (FreeTypeBindings.InitFreeType(out _ftLibrary) != 0)
        {
            throw new InvalidOperationException("Failed to initialize FreeType.");
        }

        FamilyName = fontFamily;
        PixelSize = pixelSize;
        LoadAllFaces(fontFamily, pixelSize, out _fallbackFace);
        ComputeMetrics();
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
    /// Selects the face and glyph index capable of rendering <paramref name="codePoint"/>, falling back cleanly if missing.
    /// </summary>
    /// <param name="variant">Preferred face variant.</param>
    /// <param name="codePoint">Unicode scalar value to resolve.</param>
    /// <param name="face">Resolved native FreeType face handle.</param>
    /// <param name="glyphIndex">Resolved glyph index inside <paramref name="face"/>.</param>
    public bool TryResolveGlyph(FontStyleVariant variant, uint codePoint, out nint face, out uint glyphIndex)
    {
        nint primary = _faces[(int)variant];
        uint idx = FreeTypeBindings.GetCharIndex(primary, codePoint);
        if (idx != 0)
        {
            face = primary;
            glyphIndex = idx;
            return true;
        }

        if (variant != FontStyleVariant.Regular)
        {
            nint regular = _faces[(int)FontStyleVariant.Regular];
            idx = FreeTypeBindings.GetCharIndex(regular, codePoint);
            if (idx != 0)
            {
                face = regular;
                glyphIndex = idx;
                return true;
            }
        }

        if (_fallbackFace != 0)
        {
            idx = FreeTypeBindings.GetCharIndex(_fallbackFace, codePoint);
            if (idx != 0)
            {
                face = _fallbackFace;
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
        }

        if (_ftLibrary != 0)
        {
            FreeTypeBindings.DoneFreeType(_ftLibrary);
        }
    }

    private void LoadAllFaces(string fontFamily, int pixelSize, out nint fallbackFace)
    {
        int gutterPixelSize = Math.Max(9, (int)MathF.Round(pixelSize * 0.80f));
        int h1PixelSize = Math.Max(pixelSize + 4, (int)MathF.Round(pixelSize * Heading1Scale));
        int h2PixelSize = Math.Max(pixelSize + 2, (int)MathF.Round(pixelSize * Heading2Scale));
        int h3PixelSize = Math.Max(pixelSize + 1, (int)MathF.Round(pixelSize * Heading3Scale));

        string regularPath = _fontconfig.ResolveFontFile($"{fontFamily}:style=Regular")
            ?? _fontconfig.ResolveFontFile("monospace:style=Regular")
            ?? throw new InvalidOperationException($"Could not resolve monospace font '{fontFamily}'.");

        string boldPath = _fontconfig.ResolveFontFile($"{fontFamily}:style=Bold") ?? regularPath;
        string italicPath = _fontconfig.ResolveFontFile($"{fontFamily}:style=Italic") ?? regularPath;
        string boldItalicPath = _fontconfig.ResolveFontFile($"{fontFamily}:style=Bold Italic") ?? boldPath;
        string? fallbackPath = _fontconfig.ResolveFontFile("DejaVu Sans Mono:style=Regular");

        _faces[(int)FontStyleVariant.Regular] = LoadFace(regularPath, pixelSize);
        _faces[(int)FontStyleVariant.Bold] = LoadFace(boldPath, pixelSize);
        _faces[(int)FontStyleVariant.Italic] = LoadFace(italicPath, pixelSize);
        _faces[(int)FontStyleVariant.BoldItalic] = LoadFace(boldItalicPath, pixelSize);
        _faces[(int)FontStyleVariant.Gutter] = LoadFace(regularPath, gutterPixelSize);
        _faces[(int)FontStyleVariant.Heading1] = LoadFace(boldPath, h1PixelSize);
        _faces[(int)FontStyleVariant.Heading2] = LoadFace(boldPath, h2PixelSize);
        _faces[(int)FontStyleVariant.Heading3] = LoadFace(boldPath, h3PixelSize);

        fallbackFace = fallbackPath is not null && !fallbackPath.Equals(regularPath, StringComparison.Ordinal)
            ? LoadFace(fallbackPath, pixelSize)
            : 0;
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

    private void ComputeMetrics()
    {
        nint regular = _faces[(int)FontStyleVariant.Regular];
        FreeTypeBindings.ReadSizeMetrics(regular, out int asc, out int desc, out int height, out int maxAdv);

        CellWidthPx = Math.Max(6, MeasureAdvance(regular, 'M', maxAdv));
        AscenderPx = Math.Max(1, asc + 3);
        CellHeightPx = Math.Max(asc + desc + 5, height + 4);

        nint gutter = _faces[(int)FontStyleVariant.Gutter];
        FreeTypeBindings.ReadSizeMetrics(gutter, out int gAsc, out int gDesc, out _, out int gMaxAdv);
        GutterCellWidthPx = Math.Max(5, MeasureAdvance(gutter, '0', gMaxAdv));
        int gutterVisualH = Math.Max(1, gAsc + gDesc);
        GutterBaselineOffsetPx = ((CellHeightPx - gutterVisualH) / 2) + gAsc;

        _headingMetrics[0] = MeasureHeadingFace(FontStyleVariant.Heading1, Heading1Scale);
        _headingMetrics[1] = MeasureHeadingFace(FontStyleVariant.Heading2, Heading2Scale);
        _headingMetrics[2] = MeasureHeadingFace(FontStyleVariant.Heading3, Heading3Scale);
    }

    private HeadingMetrics MeasureHeadingFace(FontStyleVariant variant, float scale)
    {
        nint face = _faces[(int)variant];
        FreeTypeBindings.ReadSizeMetrics(face, out int asc, out int desc, out int height, out int maxAdv);
        int cellWidth = Math.Max(CellWidthPx, MeasureAdvance(face, 'M', maxAdv));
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
