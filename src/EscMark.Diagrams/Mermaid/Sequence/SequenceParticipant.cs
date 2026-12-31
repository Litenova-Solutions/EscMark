namespace EscMark.Diagrams.Mermaid.Sequence;

internal sealed class SequenceParticipant
{
    public required string Id { get; init; }
    public required string Label { get; set; }
    public bool IsActor { get; set; }
    public int Index { get; set; }
    public double CenterX { get; set; }
    public double BoxWidth { get; set; }
}
