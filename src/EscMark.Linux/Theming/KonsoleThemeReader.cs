using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench;
using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Abstractions.Theming;

namespace EscMark.Linux.Theming;

/// <summary>
/// Reads KDE Konsole <c>.colorscheme</c> INI files into semantic <see cref="ColorPalette"/> instances via <see cref="WorkbenchFactory.AssemblePaletteFromAnsi"/>.
/// </summary>
internal sealed class KonsoleThemeReader : IThemeReader
{
    private readonly IFileSystem _fileSystem;
    private readonly IDiagnosticSink? _diagnostics;

    /// <summary>Creates a Konsole colorscheme reader.</summary>
    /// <param name="fileSystem">Filesystem abstraction used to read <c>.colorscheme</c> files.</param>
    /// <param name="diagnostics">Optional sink for non-fatal I/O warnings.</param>
    public KonsoleThemeReader(IFileSystem fileSystem, IDiagnosticSink? diagnostics = null)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        _fileSystem = fileSystem;
        _diagnostics = diagnostics;
    }

    /// <inheritdoc />
    public ColorPalette? LoadFromFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)
            || !filePath.EndsWith(".colorscheme", StringComparison.OrdinalIgnoreCase)
            || !_fileSystem.FileExists(filePath))
        {
            return null;
        }

        try
        {
            Dictionary<string, RgbaColor> colors = new(StringComparer.OrdinalIgnoreCase);
            string name = Path.GetFileNameWithoutExtension(filePath);
            ParseColorScheme(filePath, colors, ref name);

            if (!colors.TryGetValue("Background", out RgbaColor bg) || !colors.TryGetValue("Foreground", out RgbaColor fg))
            {
                return null;
            }

            return WorkbenchFactory.AssemblePaletteFromAnsi(
                name: name,
                filePath: filePath,
                background: bg,
                foreground: fg,
                red: Pick(colors, "Color1Intense", "Color1"),
                green: Pick(colors, "Color2Intense", "Color2"),
                yellow: Pick(colors, "Color3Intense", "Color3"),
                blue: Pick(colors, "Color4Intense", "Color4"),
                purple: Pick(colors, "Color5Intense", "Color5"),
                cyan: Pick(colors, "Color6Intense", "Color6"),
                foregroundBright: Pick(colors, "ForegroundIntense"),
                muted: Pick(colors, "Color0Intense"));
        }
        catch (IOException ex)
        {
            _diagnostics?.ReportWarning(nameof(KonsoleThemeReader), $"Failed to read Konsole colorscheme '{filePath}'.", ex);
            return null;
        }
        catch (UnauthorizedAccessException ex)
        {
            _diagnostics?.ReportWarning(nameof(KonsoleThemeReader), $"Access denied reading Konsole colorscheme '{filePath}'.", ex);
            return null;
        }
    }

    private void ParseColorScheme(string filePath, Dictionary<string, RgbaColor> colors, ref string name)
    {
        string? section = null;
        foreach (string rawLine in _fileSystem.ReadLines(filePath))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line[0] is '#' or ';')
            {
                continue;
            }

            if (line[0] == '[' && line[^1] == ']')
            {
                section = line[1..^1].Trim();
                continue;
            }

            int eq = line.IndexOf('=');
            if (eq <= 0 || section is null)
            {
                continue;
            }

            string key = line[..eq].Trim();
            string value = line[(eq + 1)..].Trim();
            if (string.Equals(section, "General", StringComparison.OrdinalIgnoreCase)
                && string.Equals(key, "Description", StringComparison.OrdinalIgnoreCase)
                && value.Length > 0)
            {
                name = value;
                continue;
            }

            if (string.Equals(key, "Color", StringComparison.OrdinalIgnoreCase) && RgbaColor.TryParseCsv(value, out RgbaColor parsed))
            {
                colors[section] = parsed;
            }
        }
    }

    private static RgbaColor? Pick(Dictionary<string, RgbaColor> colors, string primary, string? fallback = null)
    {
        if (colors.TryGetValue(primary, out RgbaColor value))
        {
            return value;
        }

        if (fallback is not null && colors.TryGetValue(fallback, out RgbaColor fb))
        {
            return fb;
        }

        return null;
    }
}
