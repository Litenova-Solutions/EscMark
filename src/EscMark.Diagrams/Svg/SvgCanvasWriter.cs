using System.Globalization;
using System.Text;
using EscMark.Diagrams.Abstractions;

namespace EscMark.Diagrams.Svg;

internal sealed class SvgCanvasWriter
{
    private readonly StringBuilder _defs = new();
    private readonly StringBuilder _body = new();
    private readonly HashSet<string> _markerIds = new(StringComparer.Ordinal);

    public void AddMarker(SvgMarkerDefinition marker)
    {
        if (!_markerIds.Add(marker.Id))
        {
            return;
        }

        var strokeAttr = marker.Stroke.HasValue
            ? $" stroke=\"{FormatColor(marker.Stroke.Value)}\" stroke-width=\"{Fmt(marker.StrokeWidth)}\""
            : string.Empty;

        _defs.Append(CultureInfo.InvariantCulture,
            $"<marker id=\"{EscapeXml(marker.Id)}\" viewBox=\"0 0 {Fmt(marker.ViewBoxWidth)} {Fmt(marker.ViewBoxHeight)}\" refX=\"{Fmt(marker.RefX)}\" refY=\"{Fmt(marker.RefY)}\" markerWidth=\"{Fmt(marker.MarkerWidth)}\" markerHeight=\"{Fmt(marker.MarkerHeight)}\" orient=\"{EscapeXml(marker.Orient)}\">");
        _defs.Append(CultureInfo.InvariantCulture,
            $"<path d=\"{EscapeXml(marker.PathData)}\" fill=\"{FormatColor(marker.Fill)}\"{strokeAttr} />");
        _defs.Append("</marker>\n");
    }

    public void AddArrowMarker(string id, DiagramColor color, double size = 8.0)
    {
        AddMarker(new SvgMarkerDefinition
        {
            Id = id,
            PathData = "M 0 0 L 10 5 L 0 10 z",
            ViewBoxWidth = 10,
            ViewBoxHeight = 10,
            RefX = 9.2,
            RefY = 5,
            MarkerWidth = size,
            MarkerHeight = size,
            Fill = color
        });
    }

    public void AddOpenArrowMarker(string id, DiagramColor color, double size = 9.0)
    {
        var strokeAttr = $" stroke=\"{FormatColor(color)}\" stroke-width=\"1.5\" stroke-linecap=\"round\" stroke-linejoin=\"round\"";
        if (!_markerIds.Add(id))
        {
            return;
        }

        _defs.Append(CultureInfo.InvariantCulture,
            $"<marker id=\"{EscapeXml(id)}\" viewBox=\"0 0 10 10\" refX=\"9\" refY=\"5\" markerWidth=\"{Fmt(size)}\" markerHeight=\"{Fmt(size)}\" orient=\"auto-start-reverse\">");
        _defs.Append(CultureInfo.InvariantCulture,
            $"<path d=\"M 1 1 L 9 5 L 1 9\" fill=\"none\"{strokeAttr} />");
        _defs.Append("</marker>\n");
    }

    public void AddHollowTriangleMarker(string id, DiagramColor fill, DiagramColor stroke, double size = 11.0)
    {
        AddMarker(new SvgMarkerDefinition
        {
            Id = id,
            PathData = "M 1 1 L 11 6 L 1 11 z",
            ViewBoxWidth = 12,
            ViewBoxHeight = 12,
            RefX = 11,
            RefY = 6,
            MarkerWidth = size,
            MarkerHeight = size,
            Fill = fill,
            Stroke = stroke,
            StrokeWidth = 1.4
        });
    }

    public void AddDiamondMarker(string id, DiagramColor fill, DiagramColor stroke, double size = 12.0)
    {
        AddMarker(new SvgMarkerDefinition
        {
            Id = id,
            PathData = "M 0 6 L 6 1 L 12 6 L 6 11 z",
            ViewBoxWidth = 12,
            ViewBoxHeight = 12,
            RefX = 12,
            RefY = 6,
            MarkerWidth = size,
            MarkerHeight = size,
            Fill = fill,
            Stroke = stroke,
            StrokeWidth = 1.3
        });
    }

    public void AddCircleMarker(string id, DiagramColor fill, DiagramColor stroke, double size = 8.0)
    {
        if (!_markerIds.Add(id))
        {
            return;
        }

        _defs.Append(CultureInfo.InvariantCulture,
            $"<marker id=\"{EscapeXml(id)}\" viewBox=\"0 0 10 10\" refX=\"5\" refY=\"5\" markerWidth=\"{Fmt(size)}\" markerHeight=\"{Fmt(size)}\" orient=\"auto\">");
        _defs.Append(CultureInfo.InvariantCulture,
            $"<circle cx=\"5\" cy=\"5\" r=\"3.5\" fill=\"{FormatColor(fill)}\" stroke=\"{FormatColor(stroke)}\" stroke-width=\"1.4\" />");
        _defs.Append("</marker>\n");
    }

    public void AddCrossMarker(string id, DiagramColor stroke, double size = 9.0)
    {
        if (!_markerIds.Add(id))
        {
            return;
        }

        _defs.Append(CultureInfo.InvariantCulture,
            $"<marker id=\"{EscapeXml(id)}\" viewBox=\"0 0 10 10\" refX=\"5\" refY=\"5\" markerWidth=\"{Fmt(size)}\" markerHeight=\"{Fmt(size)}\" orient=\"auto\">");
        _defs.Append(CultureInfo.InvariantCulture,
            $"<path d=\"M 1.5 1.5 L 8.5 8.5 M 8.5 1.5 L 1.5 8.5\" fill=\"none\" stroke=\"{FormatColor(stroke)}\" stroke-width=\"1.8\" stroke-linecap=\"round\" />");
        _defs.Append("</marker>\n");
    }

    public void DrawRect(
        double x,
        double y,
        double width,
        double height,
        DiagramColor fill,
        DiagramColor? stroke = null,
        double strokeWidth = 1.4,
        double rx = 0,
        string? dashArray = null,
        bool fillNone = false)
    {
        _body.Append(CultureInfo.InvariantCulture,
            $"<rect x=\"{Fmt(x)}\" y=\"{Fmt(y)}\" width=\"{Fmt(System.Math.Max(0, width))}\" height=\"{Fmt(System.Math.Max(0, height))}\"");
        if (rx > 0)
        {
            _body.Append(CultureInfo.InvariantCulture, $" rx=\"{Fmt(rx)}\" ry=\"{Fmt(rx)}\"");
        }

        _body.Append(fillNone ? " fill=\"none\"" : $" fill=\"{FormatColor(fill)}\"");
        if (stroke.HasValue && strokeWidth > 0)
        {
            _body.Append(CultureInfo.InvariantCulture,
                $" stroke=\"{FormatColor(stroke.Value)}\" stroke-width=\"{Fmt(strokeWidth)}\"");
            if (!string.IsNullOrEmpty(dashArray))
            {
                _body.Append($" stroke-dasharray=\"{EscapeXml(dashArray)}\"");
            }
        }

        _body.Append(" />\n");
    }

    public void DrawCircle(
        double cx,
        double cy,
        double r,
        DiagramColor fill,
        DiagramColor? stroke = null,
        double strokeWidth = 1.4,
        bool fillNone = false)
    {
        _body.Append(CultureInfo.InvariantCulture,
            $"<circle cx=\"{Fmt(cx)}\" cy=\"{Fmt(cy)}\" r=\"{Fmt(System.Math.Max(0, r))}\"");
        _body.Append(fillNone ? " fill=\"none\"" : $" fill=\"{FormatColor(fill)}\"");
        if (stroke.HasValue && strokeWidth > 0)
        {
            _body.Append(CultureInfo.InvariantCulture,
                $" stroke=\"{FormatColor(stroke.Value)}\" stroke-width=\"{Fmt(strokeWidth)}\"");
        }

        _body.Append(" />\n");
    }

    public void DrawEllipse(
        double cx,
        double cy,
        double rx,
        double ry,
        DiagramColor fill,
        DiagramColor? stroke = null,
        double strokeWidth = 1.4)
    {
        _body.Append(CultureInfo.InvariantCulture,
            $"<ellipse cx=\"{Fmt(cx)}\" cy=\"{Fmt(cy)}\" rx=\"{Fmt(System.Math.Max(0, rx))}\" ry=\"{Fmt(System.Math.Max(0, ry))}\" fill=\"{FormatColor(fill)}\"");
        if (stroke.HasValue && strokeWidth > 0)
        {
            _body.Append(CultureInfo.InvariantCulture,
                $" stroke=\"{FormatColor(stroke.Value)}\" stroke-width=\"{Fmt(strokeWidth)}\"");
        }

        _body.Append(" />\n");
    }

    public void DrawPolygon(
        IReadOnlyList<SvgPoint> points,
        DiagramColor fill,
        DiagramColor? stroke = null,
        double strokeWidth = 1.4,
        string? dashArray = null)
    {
        _body.Append("<polygon points=\"");
        for (var i = 0; i < points.Count; i++)
        {
            if (i > 0)
            {
                _body.Append(' ');
            }

            _body.Append(CultureInfo.InvariantCulture, $"{Fmt(points[i].X)},{Fmt(points[i].Y)}");
        }

        _body.Append($"\" fill=\"{FormatColor(fill)}\"");
        if (stroke.HasValue && strokeWidth > 0)
        {
            _body.Append(CultureInfo.InvariantCulture,
                $" stroke=\"{FormatColor(stroke.Value)}\" stroke-width=\"{Fmt(strokeWidth)}\" stroke-linejoin=\"round\"");
            if (!string.IsNullOrEmpty(dashArray))
            {
                _body.Append($" stroke-dasharray=\"{EscapeXml(dashArray)}\"");
            }
        }

        _body.Append(" />\n");
    }

    public void DrawLine(
        double x1,
        double y1,
        double x2,
        double y2,
        DiagramColor stroke,
        double strokeWidth = 1.4,
        string? dashArray = null,
        string? markerStart = null,
        string? markerEnd = null,
        string lineCap = "round")
    {
        _body.Append(CultureInfo.InvariantCulture,
            $"<line x1=\"{Fmt(x1)}\" y1=\"{Fmt(y1)}\" x2=\"{Fmt(x2)}\" y2=\"{Fmt(y2)}\" stroke=\"{FormatColor(stroke)}\" stroke-width=\"{Fmt(strokeWidth)}\" stroke-linecap=\"{EscapeXml(lineCap)}\"");
        if (!string.IsNullOrEmpty(dashArray))
        {
            _body.Append($" stroke-dasharray=\"{EscapeXml(dashArray)}\"");
        }

        if (!string.IsNullOrEmpty(markerStart))
        {
            _body.Append($" marker-start=\"url(#{EscapeXml(markerStart)})\"");
        }

        if (!string.IsNullOrEmpty(markerEnd))
        {
            _body.Append($" marker-end=\"url(#{EscapeXml(markerEnd)})\"");
        }

        _body.Append(" />\n");
    }

    public void DrawPath(
        string data,
        DiagramColor? fill,
        DiagramColor? stroke,
        double strokeWidth = 1.4,
        string? dashArray = null,
        string? markerStart = null,
        string? markerEnd = null,
        string lineCap = "round",
        string lineJoin = "round")
    {
        _body.Append($"<path d=\"{EscapeXml(data)}\"");
        _body.Append(fill.HasValue ? $" fill=\"{FormatColor(fill.Value)}\"" : " fill=\"none\"");
        if (stroke.HasValue && strokeWidth > 0)
        {
            _body.Append(CultureInfo.InvariantCulture,
                $" stroke=\"{FormatColor(stroke.Value)}\" stroke-width=\"{Fmt(strokeWidth)}\" stroke-linecap=\"{EscapeXml(lineCap)}\" stroke-linejoin=\"{EscapeXml(lineJoin)}\"");
            if (!string.IsNullOrEmpty(dashArray))
            {
                _body.Append($" stroke-dasharray=\"{EscapeXml(dashArray)}\"");
            }
        }

        if (!string.IsNullOrEmpty(markerStart))
        {
            _body.Append($" marker-start=\"url(#{EscapeXml(markerStart)})\"");
        }

        if (!string.IsNullOrEmpty(markerEnd))
        {
            _body.Append($" marker-end=\"url(#{EscapeXml(markerEnd)})\"");
        }

        _body.Append(" />\n");
    }

    public void DrawText(
        double x,
        double y,
        string text,
        DiagramColor fill,
        double fontSize = 13.0,
        string anchor = "start",
        string dominantBaseline = "alphabetic",
        bool isBold = false,
        bool isItalic = false,
        string fontFamily = SvgTextMeasurer.SansFontFamily)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        _body.Append(CultureInfo.InvariantCulture,
            $"<text x=\"{Fmt(x)}\" y=\"{Fmt(y)}\" fill=\"{FormatColor(fill)}\" font-family=\"{EscapeXml(fontFamily)}\" font-size=\"{Fmt(fontSize)}\" text-anchor=\"{EscapeXml(anchor)}\"");
        if (!string.Equals(dominantBaseline, "alphabetic", StringComparison.Ordinal))
        {
            _body.Append($" dominant-baseline=\"{EscapeXml(dominantBaseline)}\"");
        }

        if (isBold)
        {
            _body.Append(" font-weight=\"600\"");
        }

        if (isItalic)
        {
            _body.Append(" font-style=\"italic\"");
        }

        _body.Append('>');
        _body.Append(EscapeXml(text));
        _body.Append("</text>\n");
    }

    public void DrawMultiLineText(
        double cx,
        double cy,
        IReadOnlyList<string> lines,
        DiagramColor fill,
        double fontSize = 13.0,
        double lineHeightRatio = 1.32,
        bool isBold = false,
        bool isItalic = false,
        string anchor = "middle",
        string fontFamily = SvgTextMeasurer.SansFontFamily)
    {
        if (lines.Count == 0)
        {
            return;
        }

        var lineHeight = fontSize * lineHeightRatio;
        var totalHeight = lines.Count * lineHeight;
        var firstY = cy - (totalHeight / 2.0) + (lineHeight * 0.5);

        for (var i = 0; i < lines.Count; i++)
        {
            DrawText(
                cx,
                firstY + (i * lineHeight),
                lines[i],
                fill,
                fontSize,
                anchor,
                "central",
                isBold,
                isItalic,
                fontFamily);
        }
    }

    public void DrawLabelPill(
        double cx,
        double cy,
        IReadOnlyList<string> lines,
        DiagramColor background,
        DiagramColor border,
        DiagramColor textColor,
        SvgTextMeasurer measurer,
        double fontSize = 11.5)
    {
        var textWidth = measurer.MeasureMultiLineWidth(lines, fontSize);
        var textHeight = measurer.MeasureMultiLineHeight(lines.Count, fontSize, 1.25);
        var padX = 7.0;
        var padY = 3.5;
        DrawRect(
            cx - (textWidth / 2.0) - padX,
            cy - (textHeight / 2.0) - padY,
            textWidth + (padX * 2.0),
            textHeight + (padY * 2.0),
            background,
            border,
            1.0,
            4.0);
        DrawMultiLineText(cx, cy, lines, textColor, fontSize, 1.25);
    }

    public string Build(int widthPx, int heightPx, DiagramColor background)
    {
        var sb = new StringBuilder(_defs.Length + _body.Length + 256);
        sb.Append(CultureInfo.InvariantCulture,
            $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {widthPx} {heightPx}\" width=\"{widthPx}\" height=\"{heightPx}\">\n");
        if (_defs.Length > 0)
        {
            sb.Append("<defs>\n");
            sb.Append(_defs);
            sb.Append("</defs>\n");
        }

        if (background.Alpha > 0)
        {
            sb.Append(CultureInfo.InvariantCulture,
                $"<rect x=\"0\" y=\"0\" width=\"{widthPx}\" height=\"{heightPx}\" fill=\"{FormatColor(background)}\" rx=\"6\" ry=\"6\" />\n");
        }

        sb.Append(_body);
        sb.Append("</svg>\n");
        return sb.ToString();
    }

    public static string Fmt(double value)
    {
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    public static string FormatColor(DiagramColor color)
    {
        return color.Alpha == 255 ? color.ToSvgHex() : color.ToSvgRgba();
    }

    public static string EscapeXml(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(value.Length);
        foreach (var ch in value)
        {
            switch (ch)
            {
                case '&':
                    sb.Append("&amp;");
                    break;
                case '<':
                    sb.Append("&lt;");
                    break;
                case '>':
                    sb.Append("&gt;");
                    break;
                case '"':
                    sb.Append("&quot;");
                    break;
                case '\'':
                    sb.Append("&apos;");
                    break;
                default:
                    if (ch >= 0x20 || ch == '\t' || ch == '\n' || ch == '\r')
                    {
                        sb.Append(ch);
                    }
                    break;
            }
        }

        return sb.ToString();
    }
}
