using System.Runtime.InteropServices;
using System.Text;
using EscMark.Diagrams.Abstractions;
using EscMark.Linux.Imaging.Remote;
using EscMark.Markdown.Abstractions;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Parsing.Extensions;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Abstractions.Theming;

namespace EscMark.Linux.Export;

/// <summary>
/// Runtime-bound vector PDF exporter using <c>libcairo.so.2</c> and optional <c>librsvg-2.so.2</c> with zero direct ELF links.
/// </summary>
internal sealed unsafe class CairoPdfExporter
{
    private const double PageWidthPt = 595.28;
    private const double PageHeightPt = 841.89;
    private const double MarginPt = 48.0;
    private const double ContentWidthPt = PageWidthPt - (MarginPt * 2.0);
    private const int CairoFontSlantNormal = 0;
    private const int CairoFontWeightNormal = 0;
    private const int CairoFontWeightBold = 1;

    private static readonly Lazy<NativeApi?> Api = new(LoadNativeApi);
    private readonly IDiagnosticSink? _diagnostics;

    /// <summary>Creates a runtime-bound Cairo vector PDF exporter.</summary>
    /// <param name="diagnostics">Optional diagnostic sink for missing native libraries or export failures.</param>
    public CairoPdfExporter(IDiagnosticSink? diagnostics = null)
    {
        _diagnostics = diagnostics;
    }

    /// <summary>Exports <paramref name="document"/> to a multi-page A4 vector PDF at <paramref name="outputPath"/>.</summary>
    /// <param name="document">Source Markdown document.</param>
    /// <param name="diagramRenderer">Renderer for vector Mermaid diagrams and LaTeX display math.</param>
    /// <param name="palette">Active semantic color palette.</param>
    /// <param name="isDarkTheme">Whether to use dark diagram colors or print-friendly light colors.</param>
    /// <param name="outputPath">Destination PDF file path.</param>
    /// <param name="errorMessage">User-facing error message when export fails.</param>
    public bool Export(
        IMarkdownDocument document,
        IDiagramRenderer diagramRenderer,
        ColorPalette palette,
        bool isDarkTheme,
        string outputPath,
        out string? errorMessage)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(diagramRenderer);
        ArgumentNullException.ThrowIfNull(palette);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        NativeApi? api = Api.Value;
        if (api is null)
        {
            const string missing = "PDF export requires libcairo.so.2, which was not found on this system.";
            _diagnostics?.ReportWarning(nameof(CairoPdfExporter), missing);
            errorMessage = missing;
            return false;
        }

        try
        {
            string? directory = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            byte[] pathBytes = ToNullTerminatedUtf8(outputPath);
            nint surface;
            fixed (byte* pathPtr = pathBytes)
            {
                surface = api.PdfSurfaceCreate(pathPtr, PageWidthPt, PageHeightPt);
            }

            if (surface == 0)
            {
                errorMessage = $"Failed to create PDF surface for '{outputPath}'.";
                return false;
            }

            nint cr = api.Create(surface);
            try
            {
                if (cr == 0)
                {
                    errorMessage = "Failed to initialize Cairo drawing context.";
                    return false;
                }

                DiagramThemeColors diagramTheme = isDarkTheme
                    ? HtmlDocumentExporter.BuildDiagramTheme(palette, isDarkTheme: true)
                    : DiagramThemeColors.DefaultLight;

                var writer = new PdfCursor(api, cr, diagramRenderer, diagramTheme);
                writer.RenderBlocks(document.Blocks);
                api.ShowPage(cr);
                api.SurfaceFinish(surface);

                errorMessage = null;
                return true;
            }
            finally
            {
                if (cr != 0)
                {
                    api.Destroy(cr);
                }

                api.SurfaceDestroy(surface);
            }
        }
        catch (IOException ex)
        {
            _diagnostics?.ReportError(nameof(CairoPdfExporter), $"Failed to write PDF export '{outputPath}'.", ex);
            errorMessage = $"PDF export failed: {ex.Message}";
            return false;
        }
        catch (UnauthorizedAccessException ex)
        {
            _diagnostics?.ReportError(nameof(CairoPdfExporter), $"Access denied writing PDF export '{outputPath}'.", ex);
            errorMessage = $"PDF export failed: {ex.Message}";
            return false;
        }
    }

    private sealed class PdfCursor
    {
        private readonly NativeApi _api;
        private readonly nint _cr;
        private readonly IDiagramRenderer _diagramRenderer;
        private readonly DiagramThemeColors _diagramTheme;

        private double _y = MarginPt;
        private AlertKind? _activeCallout;
        private bool _skipNextCalloutTitle;

        public PdfCursor(NativeApi api, nint cr, IDiagramRenderer diagramRenderer, DiagramThemeColors diagramTheme)
        {
            _api = api;
            _cr = cr;
            _diagramRenderer = diagramRenderer;
            _diagramTheme = diagramTheme;
        }

        public void RenderBlocks(IReadOnlyList<MarkdownBlock> blocks)
        {
            for (int i = 0; i < blocks.Count; i++)
            {
                switch (blocks[i])
                {
                    case MarkdownBlock.CalloutStart callout:
                        _activeCallout = callout.Kind;
                        _skipNextCalloutTitle = true;
                        EnsureSpace(28.0);
                        RenderCalloutHeader(callout.Kind);
                        break;

                    case MarkdownBlock.CalloutEnd:
                        _activeCallout = null;
                        _skipNextCalloutTitle = false;
                        _y += 6.0;
                        break;

                    case MarkdownBlock.Heading heading:
                        _skipNextCalloutTitle = false;
                        RenderHeading(heading);
                        break;

                    case MarkdownBlock.StyledText text:
                        if (_skipNextCalloutTitle)
                        {
                            _skipNextCalloutTitle = false;
                            break;
                        }

                        RenderParagraph(ExtractSpanText(text.Spans.Span), text.BlockquoteDepth);
                        break;

                    case MarkdownBlock.CodeFence code:
                        RenderCodeBlock(code);
                        break;

                    case MarkdownBlock.Table table:
                        RenderTable(table);
                        break;

                    case MarkdownBlock.HorizontalRule:
                        RenderHorizontalRule();
                        break;

                    case MarkdownBlock.Diagram diagram:
                        RenderDiagram(diagram);
                        break;

                    case MarkdownBlock.BlankLine:
                        _y += 6.0;
                        break;

                    case MarkdownBlock.DetailsStart details:
                        RenderParagraph(ExtractSpanText(details.SummarySpans.Span), details.BlockquoteDepth);
                        break;

                    case MarkdownBlock.Image img:
                        RenderImageBlock(img);
                        break;
                }
            }
        }

        private void RenderHeading(MarkdownBlock.Heading heading)
        {
            double fontSize = heading.Level switch
            {
                1 => 22.0,
                2 => 17.0,
                3 => 14.0,
                4 => 12.0,
                _ => 11.0,
            };
            double lineHeight = fontSize * 1.35;
            string text = ExtractSpanText(heading.Spans.Span).Trim();
            List<string> lines = WrapText(text, ContentWidthPt, fontSize * 0.56);

            EnsureSpace((lines.Count * lineHeight) + (heading.Level <= 2 ? 12.0 : 8.0));
            SelectFont("Sans", CairoFontWeightBold, fontSize);
            _api.SetSourceRgb(_cr, 0.12, 0.14, 0.16);

            for (int i = 0; i < lines.Count; i++)
            {
                DrawTextLine(MarginPt, _y + fontSize, lines[i]);
                _y += lineHeight;
            }

            if (heading.Level <= 2)
            {
                _api.SetSourceRgb(_cr, 0.80, 0.82, 0.86);
                _api.SetLineWidth(_cr, 0.75);
                _api.MoveTo(_cr, MarginPt, _y + 2.0);
                _api.LineTo(_cr, MarginPt + ContentWidthPt, _y + 2.0);
                _api.Stroke(_cr);
                _y += 6.0;
            }

            _y += 6.0;
        }

        private void RenderCalloutHeader(AlertKind kind)
        {
            (double r, double g, double b, string label) = GetCalloutStyle(kind);
            double boxHeight = 20.0;
            _api.SetSourceRgba(_cr, r, g, b, 0.10);
            _api.Rectangle(_cr, MarginPt, _y, ContentWidthPt, boxHeight);
            _api.Fill(_cr);

            _api.SetSourceRgb(_cr, r, g, b);
            _api.Rectangle(_cr, MarginPt, _y, 3.5, boxHeight);
            _api.Fill(_cr);

            SelectFont("Sans", CairoFontWeightBold, 10.5);
            DrawTextLine(MarginPt + 10.0, _y + 14.0, label);
            _y += boxHeight + 2.0;
        }

        private void RenderParagraph(string text, int blockquoteDepth)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            double indent = _activeCallout.HasValue ? 12.0 : Math.Min(blockquoteDepth, 3) * 14.0;
            double maxWidth = Math.Max(80.0, ContentWidthPt - indent);
            const double fontSize = 10.5;
            const double lineHeight = 14.5;
            List<string> lines = WrapText(text, maxWidth, fontSize * 0.52);

            SelectFont("Sans", CairoFontWeightNormal, fontSize);
            for (int i = 0; i < lines.Count; i++)
            {
                EnsureSpace(lineHeight);
                if (_activeCallout is { } callout)
                {
                    (double r, double g, double b, _) = GetCalloutStyle(callout);
                    _api.SetSourceRgba(_cr, r, g, b, 0.06);
                    _api.Rectangle(_cr, MarginPt, _y - 2.0, ContentWidthPt, lineHeight + 1.0);
                    _api.Fill(_cr);
                    _api.SetSourceRgb(_cr, r, g, b);
                    _api.Rectangle(_cr, MarginPt, _y - 2.0, 3.5, lineHeight + 1.0);
                    _api.Fill(_cr);
                }
                else if (blockquoteDepth > 0)
                {
                    _api.SetSourceRgb(_cr, 0.72, 0.75, 0.80);
                    _api.Rectangle(_cr, MarginPt + Math.Max(0.0, indent - 8.0), _y - 1.0, 2.5, lineHeight);
                    _api.Fill(_cr);
                }

                _api.SetSourceRgb(_cr, 0.16, 0.18, 0.20);
                DrawTextLine(MarginPt + indent, _y + 10.0, lines[i]);
                _y += lineHeight;
            }

            _y += 4.0;
        }

        private void RenderCodeBlock(MarkdownBlock.CodeFence code)
        {
            string[] lines = code.RawCode.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
            const double fontSize = 8.5;
            const double lineHeight = 11.5;
            const double padding = 8.0;
            double headerHeight = string.IsNullOrWhiteSpace(code.LanguageLabel) ? 0.0 : 15.0;
            double totalHeight = headerHeight + (lines.Length * lineHeight) + (padding * 2.0);

            if (totalHeight <= PageHeightPt - (MarginPt * 2.0))
            {
                EnsureSpace(totalHeight + 6.0);
            }
            else
            {
                EnsureSpace(headerHeight + (lineHeight * 3.0) + (padding * 2.0));
            }

            double blockTop = _y;
            double drawHeight = Math.Min(totalHeight, PageHeightPt - MarginPt - _y);
            _api.SetSourceRgb(_cr, 0.95, 0.96, 0.98);
            _api.Rectangle(_cr, MarginPt, blockTop, ContentWidthPt, drawHeight);
            _api.Fill(_cr);

            _api.SetSourceRgb(_cr, 0.82, 0.84, 0.88);
            _api.SetLineWidth(_cr, 0.6);
            _api.Rectangle(_cr, MarginPt, blockTop, ContentWidthPt, drawHeight);
            _api.Stroke(_cr);

            _y += padding;
            if (headerHeight > 0.0)
            {
                SelectFont("Sans", CairoFontWeightBold, 8.0);
                _api.SetSourceRgb(_cr, 0.42, 0.46, 0.52);
                DrawTextLine(MarginPt + padding, _y + 8.0, code.LanguageLabel);
                _y += headerHeight;
            }

            SelectFont("Monospace", CairoFontWeightNormal, fontSize);
            _api.SetSourceRgb(_cr, 0.14, 0.16, 0.20);
            for (int i = 0; i < lines.Length; i++)
            {
                if (_y + lineHeight > PageHeightPt - MarginPt)
                {
                    NewPage();
                    _y += padding;
                    SelectFont("Monospace", CairoFontWeightNormal, fontSize);
                    _api.SetSourceRgb(_cr, 0.14, 0.16, 0.20);
                }

                DrawTextLine(MarginPt + padding, _y + fontSize, TruncateForWidth(lines[i], ContentWidthPt - (padding * 2.0), fontSize * 0.6));
                _y += lineHeight;
            }

            _y += padding + 6.0;
        }

        private void RenderTable(MarkdownBlock.Table table)
        {
            if (table.Rows.Count == 0)
            {
                return;
            }

            int colCount = 0;
            for (int r = 0; r < table.Rows.Count; r++)
            {
                colCount = Math.Max(colCount, table.Rows[r].Cells.Count);
            }

            if (colCount == 0)
            {
                return;
            }

            double colWidth = ContentWidthPt / colCount;
            const double rowHeight = 18.0;
            const double fontSize = 9.0;

            for (int r = 0; r < table.Rows.Count; r++)
            {
                EnsureSpace(rowHeight + 2.0);
                double rowY = _y;
                if (r == 0)
                {
                    _api.SetSourceRgb(_cr, 0.92, 0.94, 0.97);
                    _api.Rectangle(_cr, MarginPt, rowY, ContentWidthPt, rowHeight);
                    _api.Fill(_cr);
                }

                _api.SetSourceRgb(_cr, 0.78, 0.80, 0.85);
                _api.SetLineWidth(_cr, 0.5);
                _api.Rectangle(_cr, MarginPt, rowY, ContentWidthPt, rowHeight);
                _api.Stroke(_cr);

                SelectFont("Sans", r == 0 ? CairoFontWeightBold : CairoFontWeightNormal, fontSize);
                _api.SetSourceRgb(_cr, 0.14, 0.16, 0.20);

                TableRow row = table.Rows[r];
                for (int c = 0; c < colCount; c++)
                {
                    double cellX = MarginPt + (c * colWidth);
                    if (c > 0)
                    {
                        _api.SetSourceRgb(_cr, 0.78, 0.80, 0.85);
                        _api.MoveTo(_cr, cellX, rowY);
                        _api.LineTo(_cr, cellX, rowY + rowHeight);
                        _api.Stroke(_cr);
                        _api.SetSourceRgb(_cr, 0.14, 0.16, 0.20);
                    }

                    if (c < row.Cells.Count)
                    {
                        string cellText = ExtractSpanText(row.Cells[c].Spans.Span);
                        DrawTextLine(cellX + 5.0, rowY + 12.5, TruncateForWidth(cellText, colWidth - 10.0, fontSize * 0.52));
                    }
                }

                _y += rowHeight;
            }

            _y += 8.0;
        }

        private void RenderImageBlock(MarkdownBlock.Image img)
        {
            if (_api.HasRsvg
                && img.Source.StartsWith("data:image/svg+xml", StringComparison.OrdinalIgnoreCase)
                && DataUriImageDecoder.TryDecode(img.Source, 2 * 1024 * 1024, out byte[]? svgBytes, out _)
                && svgBytes is not null)
            {
                string svg = Encoding.UTF8.GetString(svgBytes);
                double drawW = Math.Min(ContentWidthPt, img.PreferredWidthPx ?? 200.0);
                double drawH = Math.Min(120.0, img.PreferredHeightPx ?? 36.0);
                EnsureSpace(drawH + 10.0);
                if (TryRenderSvgToCairo(svg, MarginPt, _y, drawW, drawH))
                {
                    _y += drawH + 10.0;
                    return;
                }
            }

            string label = img.Source.StartsWith("data:", StringComparison.OrdinalIgnoreCase)
                ? (string.IsNullOrWhiteSpace(img.AltText) ? "Embedded image" : img.AltText)
                : string.IsNullOrWhiteSpace(img.AltText)
                    ? img.Source
                    : $"{img.AltText} ({img.Source})";
            RenderParagraph($"[Image: {label}]", img.BlockquoteDepth);
        }

        private void RenderDiagram(MarkdownBlock.Diagram diagram)
        {
            DiagramKind kind = diagram.Kind == DiagramBlockKind.MathDisplay
                ? DiagramKind.MathDisplay
                : DiagramKind.Mermaid;
            DiagramRenderResult result = _diagramRenderer.Render(kind, diagram.RawSource, _diagramTheme);
            if (result is DiagramRenderResult.Rendered rendered && _api.HasRsvg)
            {
                double maxH = PageHeightPt - (MarginPt * 2.0) - 24.0;
                double scale = Math.Min(1.0, Math.Min(ContentWidthPt / Math.Max(1.0, rendered.WidthPx), maxH / Math.Max(1.0, rendered.HeightPx)));
                double drawW = rendered.WidthPx * scale;
                double drawH = rendered.HeightPx * scale;
                EnsureSpace(drawH + 12.0);

                if (TryRenderSvgToCairo(rendered.Svg, MarginPt + ((ContentWidthPt - drawW) * 0.5), _y, drawW, drawH))
                {
                    _y += drawH + 10.0;
                    return;
                }
            }

            RenderCodeBlock(new MarkdownBlock.CodeFence
            {
                SourceOffset = diagram.SourceOffset,
                SourceLine = diagram.SourceLine,
                BlockquoteDepth = diagram.BlockquoteDepth,
                LanguageLabel = diagram.LanguageLabel,
                RawCode = diagram.RawSource,
                Lines = diagram.FallbackLines,
            });
        }

        private bool TryRenderSvgToCairo(string svg, double x, double y, double width, double height)
        {
            byte[] svgBytes = Encoding.UTF8.GetBytes(svg);
            nint handle;
            nint error = 0;
            fixed (byte* svgPtr = svgBytes)
            {
                handle = _api.RsvgHandleNewFromData(svgPtr, (nuint)svgBytes.Length, &error);
            }

            if (handle == 0)
            {
                return false;
            }

            try
            {
                var viewport = new RsvgRectangle
                {
                    X = x,
                    Y = y,
                    Width = width,
                    Height = height,
                };
                error = 0;
                return _api.RsvgHandleRenderDocument(handle, _cr, &viewport, &error) != 0;
            }
            finally
            {
                _api.ObjectUnref(handle);
            }
        }

        private void RenderHorizontalRule()
        {
            EnsureSpace(14.0);
            _y += 6.0;
            _api.SetSourceRgb(_cr, 0.78, 0.80, 0.84);
            _api.SetLineWidth(_cr, 0.8);
            _api.MoveTo(_cr, MarginPt, _y);
            _api.LineTo(_cr, MarginPt + ContentWidthPt, _y);
            _api.Stroke(_cr);
            _y += 8.0;
        }

        private void EnsureSpace(double neededHeight)
        {
            if (_y + neededHeight > PageHeightPt - MarginPt && _y > MarginPt + 1.0)
            {
                NewPage();
            }
        }

        private void NewPage()
        {
            _api.ShowPage(_cr);
            _y = MarginPt;
        }

        private void SelectFont(string family, int weight, double sizePt)
        {
            byte[] familyBytes = ToNullTerminatedUtf8(family);
            fixed (byte* familyPtr = familyBytes)
            {
                _api.SelectFontFace(_cr, familyPtr, CairoFontSlantNormal, weight);
            }

            _api.SetFontSize(_cr, sizePt);
        }

        private void DrawTextLine(double x, double baselineY, string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            _api.MoveTo(_cr, x, baselineY);
            byte[] utf8 = ToNullTerminatedUtf8(text);
            fixed (byte* ptr = utf8)
            {
                _api.ShowText(_cr, ptr);
            }
        }

        private static (double R, double G, double B, string Label) GetCalloutStyle(AlertKind kind) => kind switch
        {
            AlertKind.Tip => (0.10, 0.50, 0.22, "TIP"),
            AlertKind.Important => (0.51, 0.31, 0.87, "IMPORTANT"),
            AlertKind.Warning => (0.60, 0.40, 0.00, "WARNING"),
            AlertKind.Caution => (0.81, 0.13, 0.18, "CAUTION"),
            _ => (0.04, 0.41, 0.85, "NOTE"),
        };

        private static string ExtractSpanText(ReadOnlySpan<StyledSpan> spans)
        {
            if (spans.Length == 0)
            {
                return string.Empty;
            }

            var sb = new StringBuilder();
            for (int i = 0; i < spans.Length; i++)
            {
                if (spans[i].Style.Flags.HasFlag(TextStyleFlags.InlineImage))
                {
                    continue;
                }

                sb.Append(spans[i].TextSpan);
            }

            return sb.ToString();
        }

        private static List<string> WrapText(string text, double maxWidthPt, double approxCharWidthPt)
        {
            int maxChars = Math.Max(12, (int)(maxWidthPt / Math.Max(1.0, approxCharWidthPt)));
            var result = new List<string>();
            string[] paragraphs = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
            for (int p = 0; p < paragraphs.Length; p++)
            {
                string line = paragraphs[p];
                if (line.Length <= maxChars)
                {
                    result.Add(line);
                    continue;
                }

                int start = 0;
                while (start < line.Length)
                {
                    int remaining = line.Length - start;
                    if (remaining <= maxChars)
                    {
                        result.Add(line[start..]);
                        break;
                    }

                    int breakPos = line.LastIndexOf(' ', start + maxChars, maxChars);
                    if (breakPos <= start)
                    {
                        result.Add(line.Substring(start, maxChars));
                        start += maxChars;
                    }
                    else
                    {
                        result.Add(line[start..breakPos]);
                        start = breakPos + 1;
                    }
                }
            }

            return result;
        }

        private static string TruncateForWidth(string text, double maxWidthPt, double approxCharWidthPt)
        {
            int maxChars = Math.Max(4, (int)(maxWidthPt / Math.Max(1.0, approxCharWidthPt)));
            return text.Length <= maxChars ? text : text[..Math.Max(1, maxChars - 3)] + "...";
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RsvgRectangle
    {
        public double X;
        public double Y;
        public double Width;
        public double Height;
    }

    private sealed class NativeApi
    {
        public required delegate* unmanaged[Cdecl]<byte*, double, double, nint> PdfSurfaceCreate { get; init; }
        public required delegate* unmanaged[Cdecl]<nint, nint> Create { get; init; }
        public required delegate* unmanaged[Cdecl]<nint, byte*, int, int, void> SelectFontFace { get; init; }
        public required delegate* unmanaged[Cdecl]<nint, double, void> SetFontSize { get; init; }
        public required delegate* unmanaged[Cdecl]<nint, double, double, double, void> SetSourceRgb { get; init; }
        public required delegate* unmanaged[Cdecl]<nint, double, double, double, double, void> SetSourceRgba { get; init; }
        public required delegate* unmanaged[Cdecl]<nint, double, void> SetLineWidth { get; init; }
        public required delegate* unmanaged[Cdecl]<nint, double, double, void> MoveTo { get; init; }
        public required delegate* unmanaged[Cdecl]<nint, double, double, void> LineTo { get; init; }
        public required delegate* unmanaged[Cdecl]<nint, byte*, void> ShowText { get; init; }
        public required delegate* unmanaged[Cdecl]<nint, double, double, double, double, void> Rectangle { get; init; }
        public required delegate* unmanaged[Cdecl]<nint, void> Fill { get; init; }
        public required delegate* unmanaged[Cdecl]<nint, void> Stroke { get; init; }
        public required delegate* unmanaged[Cdecl]<nint, void> ShowPage { get; init; }
        public required delegate* unmanaged[Cdecl]<nint, void> SurfaceFinish { get; init; }
        public required delegate* unmanaged[Cdecl]<nint, void> Destroy { get; init; }
        public required delegate* unmanaged[Cdecl]<nint, void> SurfaceDestroy { get; init; }

        public delegate* unmanaged[Cdecl]<byte*, nuint, nint*, nint> RsvgHandleNewFromData { get; init; }
        public delegate* unmanaged[Cdecl]<nint, nint, RsvgRectangle*, nint*, int> RsvgHandleRenderDocument { get; init; }
        public delegate* unmanaged[Cdecl]<nint, void> ObjectUnref { get; init; }

        public bool HasRsvg => RsvgHandleNewFromData != null && RsvgHandleRenderDocument != null && ObjectUnref != null;
    }

    private static NativeApi? LoadNativeApi()
    {
        if (!NativeLibrary.TryLoad("libcairo.so.2", out nint cairo))
        {
            return null;
        }

        if (!TryGet(cairo, "cairo_pdf_surface_create", out nint pdfSurfaceCreate)
            || !TryGet(cairo, "cairo_create", out nint create)
            || !TryGet(cairo, "cairo_select_font_face", out nint selectFontFace)
            || !TryGet(cairo, "cairo_set_font_size", out nint setFontSize)
            || !TryGet(cairo, "cairo_set_source_rgb", out nint setSourceRgb)
            || !TryGet(cairo, "cairo_set_source_rgba", out nint setSourceRgba)
            || !TryGet(cairo, "cairo_set_line_width", out nint setLineWidth)
            || !TryGet(cairo, "cairo_move_to", out nint moveTo)
            || !TryGet(cairo, "cairo_line_to", out nint lineTo)
            || !TryGet(cairo, "cairo_show_text", out nint showText)
            || !TryGet(cairo, "cairo_rectangle", out nint rectangle)
            || !TryGet(cairo, "cairo_fill", out nint fill)
            || !TryGet(cairo, "cairo_stroke", out nint stroke)
            || !TryGet(cairo, "cairo_show_page", out nint showPage)
            || !TryGet(cairo, "cairo_surface_finish", out nint surfaceFinish)
            || !TryGet(cairo, "cairo_destroy", out nint destroy)
            || !TryGet(cairo, "cairo_surface_destroy", out nint surfaceDestroy))
        {
            return null;
        }

        nint rsvgNew = 0;
        nint rsvgRender = 0;
        nint gObjectUnref = 0;
        if (NativeLibrary.TryLoad("librsvg-2.so.2", out nint rsvg)
            && NativeLibrary.TryLoad("libgobject-2.0.so.0", out nint gobject))
        {
            _ = TryGet(rsvg, "rsvg_handle_new_from_data", out rsvgNew);
            _ = TryGet(rsvg, "rsvg_handle_render_document", out rsvgRender);
            _ = TryGet(gobject, "g_object_unref", out gObjectUnref);
        }

        return new NativeApi
        {
            PdfSurfaceCreate = (delegate* unmanaged[Cdecl]<byte*, double, double, nint>)pdfSurfaceCreate,
            Create = (delegate* unmanaged[Cdecl]<nint, nint>)create,
            SelectFontFace = (delegate* unmanaged[Cdecl]<nint, byte*, int, int, void>)selectFontFace,
            SetFontSize = (delegate* unmanaged[Cdecl]<nint, double, void>)setFontSize,
            SetSourceRgb = (delegate* unmanaged[Cdecl]<nint, double, double, double, void>)setSourceRgb,
            SetSourceRgba = (delegate* unmanaged[Cdecl]<nint, double, double, double, double, void>)setSourceRgba,
            SetLineWidth = (delegate* unmanaged[Cdecl]<nint, double, void>)setLineWidth,
            MoveTo = (delegate* unmanaged[Cdecl]<nint, double, double, void>)moveTo,
            LineTo = (delegate* unmanaged[Cdecl]<nint, double, double, void>)lineTo,
            ShowText = (delegate* unmanaged[Cdecl]<nint, byte*, void>)showText,
            Rectangle = (delegate* unmanaged[Cdecl]<nint, double, double, double, double, void>)rectangle,
            Fill = (delegate* unmanaged[Cdecl]<nint, void>)fill,
            Stroke = (delegate* unmanaged[Cdecl]<nint, void>)stroke,
            ShowPage = (delegate* unmanaged[Cdecl]<nint, void>)showPage,
            SurfaceFinish = (delegate* unmanaged[Cdecl]<nint, void>)surfaceFinish,
            Destroy = (delegate* unmanaged[Cdecl]<nint, void>)destroy,
            SurfaceDestroy = (delegate* unmanaged[Cdecl]<nint, void>)surfaceDestroy,
            RsvgHandleNewFromData = (delegate* unmanaged[Cdecl]<byte*, nuint, nint*, nint>)rsvgNew,
            RsvgHandleRenderDocument = (delegate* unmanaged[Cdecl]<nint, nint, RsvgRectangle*, nint*, int>)rsvgRender,
            ObjectUnref = (delegate* unmanaged[Cdecl]<nint, void>)gObjectUnref,
        };
    }

    private static bool TryGet(nint handle, string symbol, out nint address)
        => NativeLibrary.TryGetExport(handle, symbol, out address);

    private static byte[] ToNullTerminatedUtf8(string value)
    {
        int maxBytes = Encoding.UTF8.GetByteCount(value);
        byte[] buffer = new byte[maxBytes + 1];
        Encoding.UTF8.GetBytes(value, buffer);
        return buffer;
    }
}
