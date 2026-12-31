namespace EscMark.Diagrams.Mermaid.Flowchart;

internal sealed class FlowchartNode
{
    public required string Id { get; init; }
    public required IReadOnlyList<string> Lines { get; set; }
    public FlowchartShape Shape { get; set; } = FlowchartShape.Rectangle;
    public string? SubgraphId { get; set; }
    public string? ClassName { get; set; }
    public FlowchartStyleDef? InlineStyle { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
}
