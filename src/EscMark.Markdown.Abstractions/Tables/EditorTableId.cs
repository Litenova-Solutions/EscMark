namespace EscMark.Markdown.Abstractions.Tables;

/// <summary>
/// Typed zero-based identifier for a Markdown pipe table located inside the raw editor buffer.
/// </summary>
/// <param name="Value">Zero-based index of the table within the editor buffer.</param>
public readonly record struct EditorTableId(int Value);
