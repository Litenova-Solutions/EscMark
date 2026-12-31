using EscMark.Diagrams.Abstractions;
using EscMark.Diagrams.Math;
using EscMark.Diagrams.Mermaid;

namespace EscMark.Diagrams;

/// <summary>
/// Public entry point creating <see cref="IDiagramRenderer"/> instances for Mermaid diagrams and LaTeX display math.
/// </summary>
public sealed class DiagramRendererFactory
{
    private DiagramRendererFactory()
    {
    }

    /// <summary>
    /// Creates a default <see cref="IDiagramRenderer"/> instance supporting Mermaid diagrams and display math.
    /// </summary>
    /// <returns>A ready-to-use <see cref="IDiagramRenderer"/>.</returns>
    public static IDiagramRenderer CreateDefault()
    {
        return new DiagramRenderer(new MermaidDiagramDispatcher(), new MathRenderer());
    }
}
