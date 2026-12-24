namespace EscMark.Markdown.Syntax;

/// <summary>
/// Transient per-line hints supplied when highlighting a Markdown line.
/// </summary>
internal sealed class EditorLineContext
{
    public static EditorLineContext None { get; } = new();

    public bool IsTableHeader { get; init; }

    public bool IsTableDelimiter { get; init; }
}
