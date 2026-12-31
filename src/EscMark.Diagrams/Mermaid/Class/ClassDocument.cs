namespace EscMark.Diagrams.Mermaid.Class;

internal sealed class ClassDocument
{
    public List<ClassDefinition> Classes { get; } = [];
    public Dictionary<string, ClassDefinition> ClassMap { get; } = new(StringComparer.Ordinal);
    public List<ClassRelation> Relations { get; } = [];
}
