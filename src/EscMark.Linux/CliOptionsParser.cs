using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Linux;

/// <summary>
/// Parses command-line arguments into <see cref="CliOptions"/> using shared workbench parsers and bounds.
/// </summary>
internal sealed class CliOptionsParser
{
    private readonly IUiStyleParser _styleParser;
    private readonly IViewModeParser _viewModeParser;

    /// <summary>Creates a CLI options parser with explicit style and view-mode parsers.</summary>
    /// <param name="styleParser">Parser for UI style names and aliases.</param>
    /// <param name="viewModeParser">Parser for startup view mode names and aliases.</param>
    public CliOptionsParser(IUiStyleParser styleParser, IViewModeParser viewModeParser)
    {
        ArgumentNullException.ThrowIfNull(styleParser);
        ArgumentNullException.ThrowIfNull(viewModeParser);
        _styleParser = styleParser;
        _viewModeParser = viewModeParser;
    }

    /// <summary>
    /// Attempts to parse <paramref name="args"/> into <paramref name="options"/>.
    /// </summary>
    /// <param name="args">Command-line arguments passed to the process.</param>
    /// <param name="options">Parsed options when successful.</param>
    /// <param name="errorMessage">User-facing error message when parsing fails.</param>
    public bool TryParse(string[] args, [NotNullWhen(true)] out CliOptions? options, out string? errorMessage)
    {
        ArgumentNullException.ThrowIfNull(args);

        string? targetPath = null;
        long maxFileSizeBytes = WorkbenchMetrics.DefaultMaxFileSizeBytes;
        string? themeArg = null;
        UiStyle? styleArg = null;
        string? fontArg = null;
        int? fontSizeArg = null;
        ViewMode? viewArg = null;
        string? dumpFramePath = null;
        int? dumpOpenMenu = null;
        bool dumpHelp = false;
        bool dumpUnsaved = false;
        bool dumpAbout = false;
        bool dumpImage = false;
        string? dumpFindQuery = null;
        string? dumpScenario = null;
        bool ignoreSavedSettings = false;
        int? windowWidth = null;
        int? windowHeight = null;
        bool benchmarkFirstFrame = false;
        string? backend = null;
        bool? loadRemoteImages = null;
        string? exportHtmlPath = null;
        string? exportPdfPath = null;

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            switch (arg)
            {
                case "-h":
                case "--help":
                    options = new CliOptions
                    {
                        ShowHelp = true,
                        TargetPath = targetPath,
                        MaxFileSizeBytes = maxFileSizeBytes,
                    };
                    errorMessage = null;
                    return true;

                case "-v":
                case "--version":
                    options = new CliOptions
                    {
                        ShowVersion = true,
                        TargetPath = targetPath,
                        MaxFileSizeBytes = maxFileSizeBytes,
                    };
                    errorMessage = null;
                    return true;

                case "--max-file-size":
                    if (!TryReadValue(args, ref i, arg, out string? sizeValue, out errorMessage))
                    {
                        options = null;
                        return false;
                    }

                    if (!long.TryParse(sizeValue, CultureInfo.InvariantCulture, out maxFileSizeBytes) || maxFileSizeBytes <= 0)
                    {
                        options = null;
                        errorMessage = "Invalid value for --max-file-size (expected positive byte count).";
                        return false;
                    }

                    break;

                case "--theme":
                    if (!TryReadValue(args, ref i, arg, out themeArg, out errorMessage))
                    {
                        options = null;
                        return false;
                    }

                    break;

                case "--style":
                    if (!TryReadValue(args, ref i, arg, out string? styleValue, out errorMessage))
                    {
                        options = null;
                        return false;
                    }

                    styleArg = _styleParser.Parse(styleValue);
                    break;

                case "--font":
                    if (!TryReadValue(args, ref i, arg, out fontArg, out errorMessage))
                    {
                        options = null;
                        return false;
                    }

                    break;

                case "--font-size":
                    if (!TryReadValue(args, ref i, arg, out string? fontSizeValue, out errorMessage))
                    {
                        options = null;
                        return false;
                    }

                    if (!int.TryParse(fontSizeValue, CultureInfo.InvariantCulture, out int pts)
                        || pts != WorkbenchMetrics.ClampFontSizePoints(pts))
                    {
                        options = null;
                        errorMessage = $"Invalid value for --font-size (expected {WorkbenchMetrics.MinFontSizePoints}..{WorkbenchMetrics.MaxFontSizePoints}).";
                        return false;
                    }

                    fontSizeArg = pts;
                    break;

                case "--view":
                    if (!TryReadValue(args, ref i, arg, out string? viewValue, out errorMessage))
                    {
                        options = null;
                        return false;
                    }

                    viewArg = _viewModeParser.Parse(viewValue);
                    break;

                case "--dump-frame":
                    if (!TryReadValue(args, ref i, arg, out dumpFramePath, out errorMessage))
                    {
                        options = null;
                        return false;
                    }

                    break;

                case "--dump-menu":
                    if (!TryReadValue(args, ref i, arg, out string? menuValue, out errorMessage))
                    {
                        options = null;
                        return false;
                    }

                    if (!int.TryParse(menuValue, CultureInfo.InvariantCulture, out int idx) || idx < 0)
                    {
                        options = null;
                        errorMessage = "Invalid value for --dump-menu (expected non-negative integer menu index).";
                        return false;
                    }

                    dumpOpenMenu = idx;
                    break;

                case "--dump-help":
                    dumpHelp = true;
                    break;

                case "--dump-unsaved":
                    dumpUnsaved = true;
                    break;

                case "--dump-about":
                    dumpAbout = true;
                    break;

                case "--dump-image":
                    dumpImage = true;
                    break;

                case "--dump-find":
                    if (!TryReadValue(args, ref i, arg, out dumpFindQuery, out errorMessage))
                    {
                        options = null;
                        return false;
                    }

                    break;

                case "--dump-scenario":
                    if (!TryReadValue(args, ref i, arg, out dumpScenario, out errorMessage))
                    {
                        options = null;
                        return false;
                    }

                    break;

                case "--no-settings":
                    ignoreSavedSettings = true;
                    break;

                case "--size":
                    if (!TryReadValue(args, ref i, arg, out string? sizeSpec, out errorMessage))
                    {
                        options = null;
                        return false;
                    }

                    int xPos = sizeSpec.IndexOfAny(['x', 'X']);
                    if (xPos <= 0
                        || xPos >= sizeSpec.Length - 1
                        || !int.TryParse(sizeSpec.AsSpan(0, xPos), CultureInfo.InvariantCulture, out int w)
                        || !int.TryParse(sizeSpec.AsSpan(xPos + 1), CultureInfo.InvariantCulture, out int h)
                        || w < 640
                        || h < 420
                        || w > 3840
                        || h > 2160)
                    {
                        options = null;
                        errorMessage = "Invalid value for --size (expected WxH between 640x420 and 3840x2160).";
                        return false;
                    }

                    windowWidth = w;
                    windowHeight = h;
                    break;

                case "--benchmark-first-frame":
                    benchmarkFirstFrame = true;
                    break;

                case "--backend":
                    if (!TryReadValue(args, ref i, arg, out string? backendValue, out errorMessage))
                    {
                        options = null;
                        return false;
                    }

                    string normalizedBackend = backendValue.Trim().ToLowerInvariant();
                    if (normalizedBackend is not ("auto" or "wayland" or "sdl2" or "offscreen"))
                    {
                        options = null;
                        errorMessage = "Invalid value for --backend (expected auto, wayland, sdl2, or offscreen).";
                        return false;
                    }

                    backend = normalizedBackend;
                    break;

                case "--remote-images":
                    loadRemoteImages = true;
                    break;

                case "--no-remote-images":
                    loadRemoteImages = false;
                    break;

                case "--export-html":
                    if (!TryReadValue(args, ref i, arg, out exportHtmlPath, out errorMessage))
                    {
                        options = null;
                        return false;
                    }

                    break;

                case "--export-pdf":
                    if (!TryReadValue(args, ref i, arg, out exportPdfPath, out errorMessage))
                    {
                        options = null;
                        return false;
                    }

                    break;

                default:
                    if (arg.StartsWith('-'))
                    {
                        options = null;
                        errorMessage = $"Unknown option: {arg}";
                        return false;
                    }

                    targetPath = arg;
                    break;
            }
        }

        options = new CliOptions
        {
            ShowHelp = false,
            TargetPath = targetPath,
            MaxFileSizeBytes = maxFileSizeBytes,
            Theme = themeArg,
            Style = styleArg,
            FontFamily = fontArg,
            FontSizePoints = fontSizeArg,
            ViewMode = viewArg,
            DumpFramePath = dumpFramePath,
            DumpOpenMenu = dumpOpenMenu,
            DumpHelp = dumpHelp,
            DumpUnsaved = dumpUnsaved,
            DumpAbout = dumpAbout,
            DumpImage = dumpImage,
            DumpFindQuery = dumpFindQuery,
            DumpScenario = dumpScenario,
            IgnoreSavedSettings = ignoreSavedSettings,
            WindowWidth = windowWidth,
            WindowHeight = windowHeight,
            BenchmarkFirstFrame = benchmarkFirstFrame,
            Backend = backend,
            LoadRemoteImages = loadRemoteImages,
            ExportHtmlPath = exportHtmlPath,
            ExportPdfPath = exportPdfPath,
        };
        errorMessage = null;
        return true;
    }

    /// <summary>Writes command-line usage documentation to <paramref name="output"/>.</summary>
    /// <param name="output">Destination writer for usage text.</param>
    public void WriteUsage(TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(output);
        output.WriteLine("Usage: escmark [path] [options]");
        output.WriteLine();
        output.WriteLine("Options:");
        output.WriteLine("  --style <flat|classic|islands|shadcn>  UI style (default: saved setting or flat)");
        output.WriteLine("  --view <mode>                          Startup layout: preview, split-h, split-v, or editor");
        output.WriteLine($"  --max-file-size <bytes>                Maximum markdown file size in bytes (default: {WorkbenchMetrics.DefaultMaxFileSizeBytes})");
        output.WriteLine("  --theme <name|path>                    Built-in palette (rider, rider-light, terminal, terminal-light, shadcn, shadcn-light), Konsole .colorscheme, or WT .json");
        output.WriteLine("  --font <family>                        Monospace font family resolved via fontconfig");
        output.WriteLine($"  --font-size <pt>                       Base font size in points ({WorkbenchMetrics.MinFontSizePoints}..{WorkbenchMetrics.MaxFontSizePoints})");
        output.WriteLine("  --backend <mode>                       Display backend: auto, wayland, sdl2, or offscreen");
        output.WriteLine("  --remote-images                        Enable remote HTTP/HTTPS image loading");
        output.WriteLine("  --no-remote-images                     Disable remote HTTP/HTTPS image loading");
        output.WriteLine("  --dump-frame <path>                    Render one frame to a PPM image and exit");
        output.WriteLine("  --export-html <path>                   Export the target document to standalone HTML5 and exit");
        output.WriteLine("  --export-pdf <path>                    Export the target document to vector PDF and exit");
        output.WriteLine("  -v, --version                          Show application version");
        output.WriteLine("  -h, --help                             Show this help text");
    }

    private static bool TryReadValue(
        string[] args,
        ref int index,
        string optionName,
        [NotNullWhen(true)] out string? value,
        out string? errorMessage)
    {
        if (index + 1 >= args.Length)
        {
            value = null;
            errorMessage = $"Missing value for option {optionName}.";
            return false;
        }

        value = args[++index];
        errorMessage = null;
        return true;
    }
}
