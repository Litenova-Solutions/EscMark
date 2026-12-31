using System.Text;
using EscMark.Diagrams.Abstractions;
using EscMark.Markdown.Abstractions;
using EscMark.Markdown.Abstractions.Parsing.Extensions;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Abstractions.Theming;

namespace EscMark.Linux.Export;

/// <summary>
/// Exports an <see cref="IMarkdownDocument"/> as a standalone HTML5 file with inline rendered Mermaid and LaTeX math SVGs.
/// </summary>
internal sealed class HtmlDocumentExporter
{
    private readonly IDiagnosticSink? _diagnostics;

    /// <summary>Creates a standalone HTML exporter.</summary>
    /// <param name="diagnostics">Optional diagnostic sink for export failures.</param>
    public HtmlDocumentExporter(IDiagnosticSink? diagnostics = null)
    {
        _diagnostics = diagnostics;
    }

    /// <summary>Exports <paramref name="document"/> to <paramref name="outputPath"/> as UTF-8 HTML5.</summary>
    /// <param name="document">Source Markdown document.</param>
    /// <param name="diagramRenderer">Renderer for Mermaid diagrams and LaTeX display math.</param>
    /// <param name="palette">Active semantic color palette.</param>
    /// <param name="title">HTML document title.</param>
    /// <param name="isDarkTheme">Whether dark theme styling is applied.</param>
    /// <param name="outputPath">Destination HTML file path.</param>
    /// <param name="errorMessage">User-facing error message when export fails.</param>
    public bool Export(
        IMarkdownDocument document,
        IDiagramRenderer diagramRenderer,
        ColorPalette palette,
        string title,
        bool isDarkTheme,
        string outputPath,
        out string? errorMessage)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(diagramRenderer);
        ArgumentNullException.ThrowIfNull(palette);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        try
        {
            DiagramThemeColors diagramTheme = BuildDiagramTheme(palette, isDarkTheme);
            var options = new HtmlExportOptions
            {
                Title = title,
                IsDarkTheme = isDarkTheme,
                RenderDiagramSvg = (kind, source) =>
                {
                    DiagramKind mapped = kind == DiagramBlockKind.MathDisplay
                        ? DiagramKind.MathDisplay
                        : DiagramKind.Mermaid;
                    return diagramRenderer.Render(mapped, source, diagramTheme) is DiagramRenderResult.Rendered rendered
                        ? rendered.Svg
                        : null;
                },
            };

            string html = document.ExportHtml(options);
            string? directory = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(outputPath, html, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            errorMessage = null;
            return true;
        }
        catch (IOException ex)
        {
            _diagnostics?.ReportError(nameof(HtmlDocumentExporter), $"Failed to write HTML export '{outputPath}'.", ex);
            errorMessage = $"HTML export failed: {ex.Message}";
            return false;
        }
        catch (UnauthorizedAccessException ex)
        {
            _diagnostics?.ReportError(nameof(HtmlDocumentExporter), $"Access denied writing HTML export '{outputPath}'.", ex);
            errorMessage = $"HTML export failed: {ex.Message}";
            return false;
        }
    }

    /// <summary>Builds a <see cref="DiagramThemeColors"/> palette from a workbench <see cref="ColorPalette"/>.</summary>
    /// <param name="palette">Source workbench color palette.</param>
    /// <param name="isDarkTheme">Whether the palette represents a dark theme.</param>
    public static DiagramThemeColors BuildDiagramTheme(ColorPalette palette, bool isDarkTheme)
    {
        ArgumentNullException.ThrowIfNull(palette);
        return new DiagramThemeColors
        {
            Background = ToDiagramColor(palette[ColorSlot.Background]),
            Surface = ToDiagramColor(palette[ColorSlot.Surface]),
            Border = ToDiagramColor(palette[ColorSlot.Border]),
            TextPrimary = ToDiagramColor(palette[ColorSlot.ForegroundPrimary]),
            TextSecondary = ToDiagramColor(palette[ColorSlot.ForegroundSecondary]),
            AccentPrimary = ToDiagramColor(palette[ColorSlot.AccentBlue]),
            AccentSecondary = ToDiagramColor(palette[ColorSlot.AccentPurple]),
            AccentSuccess = ToDiagramColor(palette[ColorSlot.AccentGreen]),
            AccentWarning = ToDiagramColor(palette[ColorSlot.AccentYellow]),
            AccentDanger = ToDiagramColor(palette[ColorSlot.AccentRed]),
            IsDark = isDarkTheme,
        };
    }

    private static DiagramColor ToDiagramColor(RgbaColor color)
        => new(color.Red, color.Green, color.Blue, color.Alpha);
}
