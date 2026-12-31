namespace EscMark.Diagrams.Layout;

internal sealed class GraphLayoutResult
{
    public required IReadOnlyDictionary<string, GraphLayoutNode> Nodes { get; init; }
    public required IReadOnlyList<GraphLayoutEdge> Edges { get; init; }
    public required double Width { get; init; }
    public required double Height { get; init; }
}
