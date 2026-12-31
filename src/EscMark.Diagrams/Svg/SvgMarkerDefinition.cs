using EscMark.Diagrams.Abstractions;

namespace EscMark.Diagrams.Svg;

internal sealed class SvgMarkerDefinition
{
    public required string Id { get; init; }
    public required string PathData { get; init; }
    public required double ViewBoxWidth { get; init; }
    public required double ViewBoxHeight { get; init; }
    public required double RefX { get; init; }
    public required double RefY { get; init; }
    public required double MarkerWidth { get; init; }
    public required double MarkerHeight { get; init; }
    public required DiagramColor Fill { get; init; }
    public DiagramColor? Stroke { get; init; }
    public double StrokeWidth { get; init; }
    public string Orient { get; init; } = "auto-start-reverse";
}
