using EscMark.Diagrams.Layout;

namespace EscMark.Diagrams.Mermaid.Flowchart;

internal sealed class FlowchartDocument
{
    public required LayoutDirection Direction { get; init; }
    public List<FlowchartNode> Nodes { get; } = [];
    public Dictionary<string, FlowchartNode> NodeMap { get; } = new(StringComparer.Ordinal);
    public List<FlowchartEdge> Edges { get; } = [];
    public List<FlowchartSubgraph> Subgraphs { get; } = [];
    public Dictionary<string, FlowchartStyleDef> ClassDefs { get; } = new(StringComparer.Ordinal);
}
