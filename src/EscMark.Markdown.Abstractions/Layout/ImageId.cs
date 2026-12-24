namespace EscMark.Markdown.Abstractions.Layout;

/// <summary>
/// Typed zero-based identifier for an image region inside a <see cref="DocumentLayout"/>.
/// </summary>
/// <param name="Value">Zero-based index of the image region within its document.</param>
public readonly record struct ImageId(int Value);
