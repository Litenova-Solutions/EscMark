namespace EscMark.Diagrams.Mermaid.Class;

internal sealed class ClassDefinition
{
    public required string Name { get; init; }
    public string? Stereotype { get; set; }
    public List<ClassMember> Fields { get; } = [];
    public List<ClassMember> Methods { get; } = [];
    public double Width { get; set; }
    public double Height { get; set; }
    public double HeaderHeight { get; set; }
}
