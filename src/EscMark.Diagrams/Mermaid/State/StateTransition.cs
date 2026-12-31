namespace EscMark.Diagrams.Mermaid.State;

internal sealed class StateTransition
{
    public required string FromId { get; init; }
    public required string ToId { get; init; }
    public string? Label { get; init; }
}
