namespace EscMark.Markdown.Abstractions.Layout.Regions;

/// <summary>
/// Typed zero-based identifier for a collapsible <see cref="DetailsRegion"/> section inside a document.
/// </summary>
/// <param name="Value">Zero-based index of the details section within its document.</param>
public readonly record struct DetailsSectionId(int Value);
