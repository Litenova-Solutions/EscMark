namespace EscMark.Diagrams.Mermaid.Class;

internal sealed class ClassRelation
{
    public required string FromId { get; init; }
    public required string ToId { get; init; }
    public required ClassRelationKind Kind { get; init; }
    public string? FromCardinality { get; init; }
    public string? ToCardinality { get; init; }
    public string? Label { get; init; }
    public bool MarkerOnStart { get; init; }
}
