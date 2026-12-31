using System.Globalization;
using EscMark.Diagrams.Abstractions;
using EscMark.Diagrams.Svg;

namespace EscMark.Diagrams.Mermaid.Pie;

internal sealed class PieRenderer
{
    private readonly SvgTextMeasurer _measurer = new();

    public DiagramRenderResult Render(PieDocument doc, DiagramThemeColors theme)
    {
        var palette = new DiagramColor[]
        {
            theme.AccentPrimary,
            theme.AccentSuccess,
            theme.AccentWarning,
            theme.AccentSecondary,
            theme.AccentDanger,
            theme.AccentPrimary.Blend(theme.AccentSuccess, 0.5),
            theme.AccentSecondary.Blend(theme.AccentPrimary, 0.5),
            theme.AccentWarning.Blend(theme.AccentDanger, 0.5)
        };

        double total = 0;
        foreach (var slice in doc.Slices)
        {
            total += slice.Value;
        }

        if (total <= 0)
        {
            return new DiagramRenderResult.SyntaxError
            {
                Message = "Pie chart total value must be greater than zero."
            };
        }

        var radius = 92.0;
        var hasTitle = !string.IsNullOrWhiteSpace(doc.Title);
        var titleHeight = hasTitle ? 38.0 : 12.0;
        var cx = 32.0 + radius;
        var cy = titleHeight + radius + 18.0;

        double maxLegendWidth = 100.0;
        var legendLabels = new List<string>(doc.Slices.Count);
        foreach (var slice in doc.Slices)
        {
            var pct = slice.Value / total * 100.0;
            var text = doc.ShowData
                ? $"{slice.Label} ({slice.Value.ToString("0.##", CultureInfo.InvariantCulture)} / {pct.ToString("0.#", CultureInfo.InvariantCulture)}%)"
                : $"{slice.Label} ({pct.ToString("0.#", CultureInfo.InvariantCulture)}%)";
            legendLabels.Add(text);
            var w = _measurer.MeasureWidth(text, 12.0) + 26.0;
            if (w > maxLegendWidth)
            {
                maxLegendWidth = w;
            }
        }

        var legendX = cx + radius + 36.0;
        var legendRowH = 24.0;
        var legendTotalH = doc.Slices.Count * legendRowH;
        var legendStartY = cy - (legendTotalH / 2.0) + (legendRowH / 2.0);

        var widthPx = (int)System.Math.Ceiling(legendX + maxLegendWidth + 28.0);
        var heightPx = (int)System.Math.Ceiling(System.Math.Max(cy + radius + 28.0, legendStartY + legendTotalH + 24.0));

        var writer = new SvgCanvasWriter();
        if (hasTitle && doc.Title is not null)
        {
            writer.DrawText(widthPx / 2.0, 26.0, doc.Title, theme.TextPrimary, 15.0, anchor: "middle", isBold: true);
        }

        var startAngle = -System.Math.PI / 2.0;
        for (var i = 0; i < doc.Slices.Count; i++)
        {
            var slice = doc.Slices[i];
            var fraction = slice.Value / total;
            var color = palette[i % palette.Length];

            if (fraction >= 0.9999)
            {
                writer.DrawCircle(cx, cy, radius, color, theme.Background, 2.0);
            }
            else if (fraction > 0)
            {
                var sweep = fraction * System.Math.PI * 2.0;
                var endAngle = startAngle + sweep;
                var x1 = cx + (radius * System.Math.Cos(startAngle));
                var y1 = cy + (radius * System.Math.Sin(startAngle));
                var x2 = cx + (radius * System.Math.Cos(endAngle));
                var y2 = cy + (radius * System.Math.Sin(endAngle));
                var largeArc = sweep > System.Math.PI ? 1 : 0;

                var d = string.Create(CultureInfo.InvariantCulture,
                    $"M {SvgCanvasWriter.Fmt(cx)} {SvgCanvasWriter.Fmt(cy)} L {SvgCanvasWriter.Fmt(x1)} {SvgCanvasWriter.Fmt(y1)} A {SvgCanvasWriter.Fmt(radius)} {SvgCanvasWriter.Fmt(radius)} 0 {largeArc} 1 {SvgCanvasWriter.Fmt(x2)} {SvgCanvasWriter.Fmt(y2)} Z");
                writer.DrawPath(d, color, theme.Background, 2.0);

                if (fraction >= 0.06)
                {
                    var midAngle = startAngle + (sweep / 2.0);
                    var lx = cx + (radius * 0.62 * System.Math.Cos(midAngle));
                    var ly = cy + (radius * 0.62 * System.Math.Sin(midAngle));
                    var pctText = $"{(fraction * 100.0).ToString("0", CultureInfo.InvariantCulture)}%";
                    writer.DrawText(lx, ly, pctText, new DiagramColor(255, 255, 255), 11.5, anchor: "middle", dominantBaseline: "central", isBold: true);
                }

                startAngle = endAngle;
            }

            // Legend item
            var lyRow = legendStartY + (i * legendRowH);
            writer.DrawRect(legendX, lyRow - 6.5, 13.0, 13.0, color, rx: 3.0);
            writer.DrawText(legendX + 20.0, lyRow, legendLabels[i], theme.TextPrimary, 12.0, dominantBaseline: "central");
        }

        var svg = writer.Build(widthPx, heightPx, theme.Background);
        return new DiagramRenderResult.Rendered
        {
            Svg = svg,
            WidthPx = widthPx,
            HeightPx = heightPx,
            DiagramType = "pie"
        };
    }
}
