namespace EscMark.Diagrams.Mermaid.Er;

internal sealed class ErEntity
{
    public required string Name { get; init; }
    public List<ErAttribute> Attributes { get; } = [];
    public double Width { get; set; }
    public double Height { get; set; }
}
