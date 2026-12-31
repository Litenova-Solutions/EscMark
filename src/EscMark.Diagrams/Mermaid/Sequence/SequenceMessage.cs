namespace EscMark.Diagrams.Mermaid.Sequence;

internal sealed class SequenceMessage
{
    public required string FromId { get; init; }
    public required string ToId { get; init; }
    public required SequenceMessageKind Kind { get; init; }
    public required string Label { get; init; }
    public required int RowIndex { get; init; }
    public bool ActivatesTarget { get; init; }
    public bool DeactivatesSource { get; init; }
}
