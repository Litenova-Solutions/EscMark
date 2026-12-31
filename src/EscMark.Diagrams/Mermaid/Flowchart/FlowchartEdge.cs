namespace EscMark.Diagrams.Mermaid.Flowchart;

internal sealed class FlowchartEdge
{
    public required string FromId { get; init; }
    public required string ToId { get; init; }
    public required FlowchartEdgeKind Kind { get; init; }
    public IReadOnlyList<string>? LabelLines { get; init; }
}
