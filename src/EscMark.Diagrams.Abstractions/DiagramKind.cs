namespace EscMark.Diagrams.Abstractions;

/// <summary>
/// Identifies the source syntax passed to <see cref="IDiagramRenderer.Render"/>.
/// </summary>
public enum DiagramKind
{
    /// <summary>
    /// Mermaid diagram syntax (flowchart, sequence, state, class, ER, or pie).
    /// </summary>
    Mermaid,

    /// <summary>
    /// LaTeX display math expression syntax.
    /// </summary>
    MathDisplay
}
