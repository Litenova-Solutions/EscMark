namespace EscMark.Diagrams.Mermaid.State;

internal sealed class StateNode
{
    public required string Id { get; init; }
    public required string Label { get; set; }
    public string? Description { get; set; }
    public bool IsStart { get; init; }
    public bool IsEnd { get; init; }
    public string? ParentCompositeId { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
}
