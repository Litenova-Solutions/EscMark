namespace EscMark.Diagrams.Mermaid.Pie;

internal sealed class PieDocument
{
    public string? Title { get; set; }
    public bool ShowData { get; set; }
    public List<PieSlice> Slices { get; } = [];
}
