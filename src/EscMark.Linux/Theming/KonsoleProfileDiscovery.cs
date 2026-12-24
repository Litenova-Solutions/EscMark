using EscMark.Workbench.Abstractions.Platform;

namespace EscMark.Linux.Theming;

/// <summary>
/// Discovers the active KDE Konsole profile colorscheme path and monospace font settings on Linux.
/// </summary>
internal sealed class KonsoleProfileDiscovery
{
    private readonly IFileSystem _fileSystem;
    private readonly IEnvironment _environment;
    private readonly IDiagnosticSink? _diagnostics;

    /// <summary>Creates a Konsole profile discovery helper.</summary>
    /// <param name="fileSystem">Filesystem abstraction used to probe Konsole configuration files.</param>
    /// <param name="environment">Environment abstraction used to resolve the user home directory.</param>
    /// <param name="diagnostics">Optional sink for non-fatal I/O warnings.</param>
    public KonsoleProfileDiscovery(IFileSystem fileSystem, IEnvironment environment, IDiagnosticSink? diagnostics = null)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentNullException.ThrowIfNull(environment);
        _fileSystem = fileSystem;
        _environment = environment;
        _diagnostics = diagnostics;
    }

    /// <summary>Reads KDE Konsole's default profile settings from <c>~/.config/konsolerc</c> and <c>~/.local/share/konsole/</c>.</summary>
    public KonsoleProfileSettings Discover()
    {
        string home = _environment.GetUserProfileDirectory();
        if (string.IsNullOrEmpty(home))
        {
            return KonsoleProfileSettings.Empty;
        }

        string configHome = _environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } cfg
            ? cfg
            : Path.Combine(home, ".config");
        string dataHome = _environment.GetEnvironmentVariable("XDG_DATA_HOME") is { Length: > 0 } data
            ? data
            : Path.Combine(home, ".local", "share");

        string konsoleRc = Path.Combine(configHome, "konsolerc");
        string konsoleDataDir = Path.Combine(dataHome, "konsole");
        string? defaultProfile = ReadIniValue(konsoleRc, "Desktop Entry", "DefaultProfile");
        if (string.IsNullOrWhiteSpace(defaultProfile))
        {
            return KonsoleProfileSettings.Empty;
        }

        string profilePath = Path.Combine(konsoleDataDir, defaultProfile);
        if (!_fileSystem.FileExists(profilePath))
        {
            return KonsoleProfileSettings.Empty;
        }

        string? colorSchemeName = ReadIniValue(profilePath, "Appearance", "ColorScheme");
        string? fontSpec = ReadIniValue(profilePath, "Appearance", "Font");
        string? fontFamily = ParseFontFamily(fontSpec);
        int? fontSize = ParseFontSizePoints(fontSpec);
        string? colorSchemePath = ResolveColorSchemePath(konsoleDataDir, colorSchemeName);

        return new KonsoleProfileSettings
        {
            ColorSchemePath = colorSchemePath,
            ColorSchemeName = colorSchemeName,
            FontFamily = fontFamily,
            FontSizePoints = fontSize,
        };
    }

    private string? ResolveColorSchemePath(string konsoleDataDir, string? colorSchemeName)
    {
        if (string.IsNullOrWhiteSpace(colorSchemeName))
        {
            return null;
        }

        string userPath = Path.Combine(konsoleDataDir, $"{colorSchemeName}.colorscheme");
        if (_fileSystem.FileExists(userPath))
        {
            return userPath;
        }

        string systemPath = Path.Combine("/usr/share/konsole", $"{colorSchemeName}.colorscheme");
        return _fileSystem.FileExists(systemPath) ? systemPath : null;
    }

    private string? ReadIniValue(string path, string targetSection, string targetKey)
    {
        if (!_fileSystem.FileExists(path))
        {
            return null;
        }

        try
        {
            string? section = null;
            foreach (string rawLine in _fileSystem.ReadLines(path))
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

                if (!string.Equals(section, targetSection, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                int eq = line.IndexOf('=');
                if (eq > 0 && string.Equals(line[..eq].Trim(), targetKey, StringComparison.OrdinalIgnoreCase))
                {
                    return line[(eq + 1)..].Trim();
                }
            }
        }
        catch (IOException ex)
        {
            _diagnostics?.ReportWarning(nameof(KonsoleProfileDiscovery), $"Failed to read Konsole INI '{path}'.", ex);
        }
        catch (UnauthorizedAccessException ex)
        {
            _diagnostics?.ReportWarning(nameof(KonsoleProfileDiscovery), $"Access denied reading Konsole INI '{path}'.", ex);
        }

        return null;
    }

    private static string? ParseFontFamily(string? fontSpec)
    {
        if (string.IsNullOrWhiteSpace(fontSpec))
        {
            return null;
        }

        int comma = fontSpec.IndexOf(',');
        string family = (comma > 0 ? fontSpec[..comma] : fontSpec).Trim();
        return family.Length > 0 ? family : null;
    }

    private static int? ParseFontSizePoints(string? fontSpec)
    {
        if (string.IsNullOrWhiteSpace(fontSpec))
        {
            return null;
        }

        string[] parts = fontSpec.Split(',');
        if (parts.Length >= 2 && int.TryParse(parts[1].Trim(), out int size) && size > 0)
        {
            return size;
        }

        return null;
    }
}

/// <summary>
/// Discovered KDE Konsole profile preferences used as defaults when no explicit CLI flag or saved setting exists.
/// </summary>
internal sealed class KonsoleProfileSettings
{
    /// <summary>Empty discovery result when Konsole configuration is unavailable.</summary>
    public static KonsoleProfileSettings Empty { get; } = new();

    /// <summary>Resolved path to the active <c>.colorscheme</c> file, if found.</summary>
    public string? ColorSchemePath { get; init; }

    /// <summary>Configured Konsole colorscheme name, if found.</summary>
    public string? ColorSchemeName { get; init; }

    /// <summary>Configured monospace font family name, if found.</summary>
    public string? FontFamily { get; init; }

    /// <summary>Configured font size in points, if found.</summary>
    public int? FontSizePoints { get; init; }
}
