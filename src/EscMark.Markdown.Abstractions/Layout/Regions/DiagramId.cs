namespace EscMark.Markdown.Abstractions.Layout.Regions;

/// <summary>
/// Typed zero-based identifier for a <see cref="DiagramRegion"/> inside a <see cref="DocumentLayout"/>.
/// </summary>
/// <param name="Value">Zero-based index of the diagram region within its document layout.</param>
public readonly record struct DiagramId(int Value);
