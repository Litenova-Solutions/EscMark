using System.Globalization;

namespace EscMark.Linux.Interop;

/// <summary>
/// Persists Fontconfig-resolved font file paths and last observed DPI scale in <c>$XDG_CACHE_HOME/escmark/fonts.v1</c>
/// so warm startups bypass loading <c>libfontconfig.so.1</c> and pre-bake glyphs at the exact HiDPI scale concurrently with SDL2 init.
/// </summary>
internal sealed class FontPathCache
{
    private readonly string? _cacheFilePath;

    public FontPathCache()
    {
        string? cacheHome = Environment.GetEnvironmentVariable("XDG_CACHE_HOME");
        if (string.IsNullOrWhiteSpace(cacheHome))
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(home))
            {
                cacheHome = Path.Combine(home, ".cache");
            }
        }

        _cacheFilePath = string.IsNullOrWhiteSpace(cacheHome)
            ? null
            : Path.Combine(cacheHome, "escmark", "fonts.v1");
    }

    public float LoadCachedDpiScale()
    {
        if (_cacheFilePath is null || !File.Exists(_cacheFilePath))
        {
            return 1.0f;
        }

        try
        {
            string[] lines = File.ReadAllLines(_cacheFilePath);
            if (lines.Length >= 7
                && float.TryParse(lines[6], NumberStyles.Float, CultureInfo.InvariantCulture, out float scale)
                && scale is >= 0.5f and <= 4.0f)
            {
                return scale;
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }

        return 1.0f;
    }

    public bool TryLoad(string family, out ResolvedFontPaths paths)
    {
        paths = default;
        if (_cacheFilePath is null || !File.Exists(_cacheFilePath))
        {
            return false;
        }

        try
        {
            string[] lines = File.ReadAllLines(_cacheFilePath);
            if (lines.Length < 6 || !string.Equals(lines[0], family, StringComparison.Ordinal))
            {
                return false;
            }

            string regular = lines[1];
            string bold = lines[2];
            string italic = lines[3];
            string boldItalic = lines[4];
            string? fallback = lines[5].Length > 0 ? lines[5] : null;

            if (!File.Exists(regular)
                || !File.Exists(bold)
                || !File.Exists(italic)
                || !File.Exists(boldItalic)
                || (fallback is not null && !File.Exists(fallback)))
            {
                return false;
            }

            paths = new ResolvedFontPaths(regular, bold, italic, boldItalic, fallback);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    public void Save(string family, in ResolvedFontPaths paths, float dpiScale = 1.0f)
    {
        if (_cacheFilePath is null)
        {
            return;
        }

        try
        {
            string? dir = Path.GetDirectoryName(_cacheFilePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string tempPath = $"{_cacheFilePath}.{Environment.ProcessId}.tmp";
            File.WriteAllLines(tempPath, [
                family,
                paths.Regular,
                paths.Bold,
                paths.Italic,
                paths.BoldItalic,
                paths.Fallback ?? string.Empty,
                dpiScale.ToString("0.###", CultureInfo.InvariantCulture),
            ]);
            File.Move(tempPath, _cacheFilePath, overwrite: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    public void UpdateDpiScale(string family, float dpiScale)
    {
        if (dpiScale is < 0.5f or > 4.0f)
        {
            return;
        }

        if (TryLoad(family, out ResolvedFontPaths paths))
        {
            float current = LoadCachedDpiScale();
            if (MathF.Abs(current - dpiScale) > 0.01f)
            {
                Save(family, in paths, dpiScale);
            }
        }
    }

    internal readonly record struct ResolvedFontPaths(
        string Regular,
        string Bold,
        string Italic,
        string BoldItalic,
        string? Fallback);
}
