namespace EscMark.Markdown.Abstractions.Layout;

/// <summary>
/// Strongly typed zero-based identifier of an <see cref="ImageStripRegion"/> within a <see cref="DocumentLayout"/>.
/// </summary>
/// <param name="Value">Zero-based region index.</param>
public readonly record struct ImageStripId(int Value);
