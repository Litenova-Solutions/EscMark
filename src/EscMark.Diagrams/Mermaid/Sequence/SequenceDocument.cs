namespace EscMark.Diagrams.Mermaid.Sequence;

internal sealed class SequenceDocument
{
    public List<SequenceParticipant> Participants { get; } = [];
    public Dictionary<string, SequenceParticipant> ParticipantMap { get; } = new(StringComparer.Ordinal);
    public List<SequenceMessage> Messages { get; } = [];
    public List<SequenceNote> Notes { get; } = [];
    public List<SequenceFragment> Fragments { get; } = [];
    public List<(string ParticipantId, int StartRow, int EndRow)> Activations { get; } = [];
    public int TotalRows { get; set; }
}
