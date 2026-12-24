namespace EscMark.Markdown.Abstractions.Layout;

/// <summary>
/// Typed zero-based identifier for a framed code block inside a <see cref="DocumentLayout"/>.
/// </summary>
/// <param name="Value">Zero-based index of the code block within its document.</param>
public readonly record struct CodeBlockId(int Value);
