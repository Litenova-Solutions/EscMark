namespace EscMark.Diagrams.Mermaid.State;

internal sealed class StateNote
{
    public required string StateId { get; init; }
    public required string Placement { get; init; }
    public required string Text { get; init; }
}
