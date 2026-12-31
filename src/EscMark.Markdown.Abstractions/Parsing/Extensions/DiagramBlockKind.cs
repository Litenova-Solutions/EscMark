namespace EscMark.Markdown.Abstractions.Parsing.Extensions;

/// <summary>
/// Identifies the renderer kind for a <see cref="MarkdownBlock.Diagram"/> block.
/// </summary>
public enum DiagramBlockKind : byte
{
    /// <summary>A fenced <c>mermaid</c> diagram block.</summary>
    Mermaid = 0,

    /// <summary>A display-mode LaTeX math block delimited by <c>$$</c>.</summary>
    MathDisplay = 1,
}
