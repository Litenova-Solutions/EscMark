namespace EscMark.Diagrams.Mermaid.Er;

internal sealed class ErAttribute
{
    public required string DataType { get; init; }
    public required string Name { get; init; }
    public string? KeyFlags { get; init; }
    public string? Comment { get; init; }
}
