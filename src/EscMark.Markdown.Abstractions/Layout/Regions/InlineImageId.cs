namespace EscMark.Markdown.Abstractions.Layout.Regions;

/// <summary>
/// Typed zero-based identifier for an <see cref="InlineImageRegion"/> inside a <see cref="DocumentLayout"/>.
/// </summary>
/// <param name="Value">Zero-based index of the inline image within its document layout.</param>
public readonly record struct InlineImageId(int Value);
