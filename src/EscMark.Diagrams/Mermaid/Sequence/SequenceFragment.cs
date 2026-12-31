namespace EscMark.Diagrams.Mermaid.Sequence;

internal sealed class SequenceFragment
{
    public required string Keyword { get; init; } // loop, alt, opt, par, critical, break
    public required string Label { get; init; }
    public required int StartRow { get; init; }
    public int EndRow { get; set; }
    public required int Depth { get; init; }
    public List<(int RowIndex, string Keyword, string Label)> Dividers { get; } = [];
    public HashSet<string> ParticipantIds { get; } = new(StringComparer.Ordinal);
}
