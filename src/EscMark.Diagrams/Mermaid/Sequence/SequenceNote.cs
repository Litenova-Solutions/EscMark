namespace EscMark.Diagrams.Mermaid.Sequence;

internal sealed class SequenceNote
{
    public required string Placement { get; init; } // left, right, over
    public required string FirstParticipantId { get; init; }
    public required string SecondParticipantId { get; init; }
    public required IReadOnlyList<string> Lines { get; init; }
    public required int RowIndex { get; init; }
}
