namespace EscMark.Diagrams.Layout;

internal sealed class GraphLayoutEdge
{
    public required int Index { get; init; }
    public required string FromId { get; init; }
    public required string ToId { get; init; }
    public bool IsReversed { get; set; }
    public double LabelWidth { get; init; }
    public double LabelHeight { get; init; }
}
