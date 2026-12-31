namespace EscMark.Diagrams.Layout;

internal sealed class GraphLayoutNode
{
    public required string Id { get; init; }
    public required double Width { get; init; }
    public required double Height { get; init; }
    public string? GroupId { get; init; }
    public int Layer { get; set; }
    public int Order { get; set; }
    public double CenterX { get; set; }
    public double CenterY { get; set; }
}
