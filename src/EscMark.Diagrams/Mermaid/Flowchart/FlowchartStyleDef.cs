using System.Globalization;
using EscMark.Diagrams.Abstractions;

namespace EscMark.Diagrams.Mermaid.Flowchart;

internal sealed class FlowchartStyleDef
{
    public DiagramColor? Fill { get; set; }
    public DiagramColor? Stroke { get; set; }
    public DiagramColor? TextColor { get; set; }
    public double? StrokeWidth { get; set; }

    public static FlowchartStyleDef Parse(string styleSpec)
    {
        var def = new FlowchartStyleDef();
        var parts = styleSpec.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var part in parts)
        {
            var colon = part.IndexOf(':');
            if (colon <= 0)
            {
                continue;
            }

            var key = part[..colon].Trim().ToLowerInvariant();
            var value = part[(colon + 1)..].Trim();

            switch (key)
            {
                case "fill":
                    def.Fill = ParseColor(value);
                    break;
                case "stroke":
                    def.Stroke = ParseColor(value);
                    break;
                case "color":
                    def.TextColor = ParseColor(value);
                    break;
                case "stroke-width":
                    var numeric = value.Replace("px", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
                    if (double.TryParse(numeric, NumberStyles.Float, CultureInfo.InvariantCulture, out var sw))
                    {
                        def.StrokeWidth = sw;
                    }
                    break;
            }
        }

        return def;
    }

    public void MergeFrom(FlowchartStyleDef other)
    {
        Fill ??= other.Fill;
        Stroke ??= other.Stroke;
        TextColor ??= other.TextColor;
        StrokeWidth ??= other.StrokeWidth;
    }

    private static DiagramColor? ParseColor(string raw)
    {
        if (string.IsNullOrEmpty(raw) || string.Equals(raw, "none", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (raw.StartsWith('#'))
        {
            var hex = raw[1..];
            if (hex.Length == 3 &&
                byte.TryParse([hex[0], hex[0]], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r3) &&
                byte.TryParse([hex[1], hex[1]], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g3) &&
                byte.TryParse([hex[2], hex[2]], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b3))
            {
                return new DiagramColor(r3, g3, b3);
            }

            if (hex.Length == 6 &&
                byte.TryParse(hex[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r6) &&
                byte.TryParse(hex[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g6) &&
                byte.TryParse(hex[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b6))
            {
                return new DiagramColor(r6, g6, b6);
            }
        }

        return null;
    }
}
