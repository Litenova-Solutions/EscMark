namespace EscMark.Diagrams.Mermaid.Er;

internal sealed class ErRelationship
{
    public required string LeftEntity { get; init; }
    public required string RightEntity { get; init; }
    public required ErCardinality LeftCardinality { get; init; }
    public required ErCardinality RightCardinality { get; init; }
    public required bool IsIdentifying { get; init; }
    public string? Label { get; init; }
}
