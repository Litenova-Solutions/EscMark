namespace EscMark.Diagrams.Abstractions;

/// <summary>
/// Renders Mermaid diagrams and LaTeX display math expressions into standalone SVG markup.
/// </summary>
public interface IDiagramRenderer
{
    /// <summary>
    /// Parses and renders the supplied source text into a standalone SVG document.
    /// </summary>
    /// <param name="kind">The input syntax kind.</param>
    /// <param name="source">The diagram or math source text.</param>
    /// <param name="theme">The semantic color palette to apply.</param>
    /// <returns>A closed <see cref="DiagramRenderResult"/> describing the outcome.</returns>
    DiagramRenderResult Render(DiagramKind kind, string source, DiagramThemeColors theme);
}
