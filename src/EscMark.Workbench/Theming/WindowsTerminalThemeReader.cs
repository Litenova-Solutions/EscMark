using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Abstractions.Theming;
using EscMark.Workbench.Diagnostics;
using EscMark.Workbench.Platform;

namespace EscMark.Workbench.Theming;

/// <summary>
/// Loads Windows Terminal JSON color scheme files using source-generated, AOT-safe deserialization.
/// </summary>
internal sealed partial class WindowsTerminalThemeReader : IThemeReader
{
    private readonly IFileSystem _fileSystem;
    private readonly IDiagnosticSink _diagnosticSink;
    private readonly ThemePaletteAssembler _paletteAssembler;

    /// <summary>Creates a Windows Terminal theme reader backed by the local filesystem and no-op diagnostic sink.</summary>
    public WindowsTerminalThemeReader()
        : this(LocalFileSystem.Default, NullDiagnosticSink.Instance, ThemePaletteAssembler.Default)
    {
    }

    /// <summary>Creates a Windows Terminal theme reader backed by explicit filesystem and diagnostic collaborators.</summary>
    public WindowsTerminalThemeReader(IFileSystem fileSystem, IDiagnosticSink diagnosticSink)
        : this(fileSystem, diagnosticSink, ThemePaletteAssembler.Default)
    {
    }

    /// <summary>Creates a Windows Terminal theme reader with explicit filesystem, diagnostic, and assembler collaborators.</summary>
    public WindowsTerminalThemeReader(
        IFileSystem fileSystem,
        IDiagnosticSink diagnosticSink,
        ThemePaletteAssembler paletteAssembler)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentNullException.ThrowIfNull(diagnosticSink);
        ArgumentNullException.ThrowIfNull(paletteAssembler);
        _fileSystem = fileSystem;
        _diagnosticSink = diagnosticSink;
        _paletteAssembler = paletteAssembler;
    }

    /// <inheritdoc/>
    public ColorPalette? LoadFromFile(string filePath)
        => TryLoad(filePath, out ColorPalette? palette) ? palette : null;

    /// <summary>Parses a Windows Terminal scheme JSON file into a <see cref="ColorPalette"/>.</summary>
    public bool TryLoad(string filePath, [NotNullWhen(true)] out ColorPalette? palette)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!_fileSystem.FileExists(filePath) || !filePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            palette = null;
            return false;
        }

        try
        {
            string json = _fileSystem.ReadAllText(filePath);
            WindowsTerminalSchemeDocument? scheme = JsonSerializer.Deserialize(
                json,
                ThemeJsonContext.Default.WindowsTerminalSchemeDocument);
            if (scheme is null
                || !RgbaColor.TryParseHex(scheme.Background, out RgbaColor bg)
                || !RgbaColor.TryParseHex(scheme.Foreground, out RgbaColor fg))
            {
                palette = null;
                return false;
            }

            palette = _paletteAssembler.Assemble(new ThemePaletteAssembler.AnsiSchemeColors
            {
                Name = string.IsNullOrWhiteSpace(scheme.Name) ? Path.GetFileNameWithoutExtension(filePath) : scheme.Name,
                FilePath = filePath,
                Background = bg,
                Foreground = fg,
                Muted = ParseOptional(scheme.BrightBlack),
                Border = ParseOptional(scheme.Black),
                SelectionBackground = ParseOptional(scheme.SelectionBackground),
                Red = ParseOptional(scheme.BrightRed ?? scheme.Red),
                Green = ParseOptional(scheme.Green),
                Yellow = ParseOptional(scheme.Yellow),
                Blue = ParseOptional(scheme.Blue),
                Purple = ParseOptional(scheme.Purple),
                Cyan = ParseOptional(scheme.Cyan),
            });
            return true;
        }
        catch (JsonException ex)
        {
            _diagnosticSink.ReportWarning(nameof(WindowsTerminalThemeReader), $"Failed to parse theme JSON '{filePath}': {ex.Message}", ex);
            palette = null;
            return false;
        }
        catch (IOException ex)
        {
            _diagnosticSink.ReportWarning(nameof(WindowsTerminalThemeReader), $"Failed to read theme JSON '{filePath}': {ex.Message}", ex);
            palette = null;
            return false;
        }
    }

    private static RgbaColor? ParseOptional(string? hex)
        => hex is not null && RgbaColor.TryParseHex(hex, out RgbaColor parsed) ? parsed : null;

    internal sealed class WindowsTerminalSchemeDocument
    {
        public string? Name { get; init; }

        public string? Background { get; init; }

        public string? Foreground { get; init; }

        public string? SelectionBackground { get; init; }

        public string? Black { get; init; }

        public string? BrightBlack { get; init; }

        public string? Red { get; init; }

        public string? BrightRed { get; init; }

        public string? Green { get; init; }

        public string? Yellow { get; init; }

        public string? Blue { get; init; }

        public string? Purple { get; init; }

        public string? Cyan { get; init; }

        public string? BrightCyan { get; init; }
    }

    [JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true)]
    [JsonSerializable(typeof(WindowsTerminalSchemeDocument))]
    internal sealed partial class ThemeJsonContext : JsonSerializerContext;
}
