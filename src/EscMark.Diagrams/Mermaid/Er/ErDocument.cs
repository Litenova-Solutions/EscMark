namespace EscMark.Diagrams.Mermaid.Er;

internal sealed class ErDocument
{
    public List<ErEntity> Entities { get; } = [];
    public Dictionary<string, ErEntity> EntityMap { get; } = new(StringComparer.Ordinal);
    public List<ErRelationship> Relationships { get; } = [];
}
