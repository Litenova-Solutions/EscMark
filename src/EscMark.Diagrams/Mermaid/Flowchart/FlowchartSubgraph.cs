namespace EscMark.Diagrams.Mermaid.Flowchart;

internal sealed class FlowchartSubgraph
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public string? ParentId { get; init; }
    public int Depth { get; init; }
    public List<string> NodeIds { get; } = [];
}
