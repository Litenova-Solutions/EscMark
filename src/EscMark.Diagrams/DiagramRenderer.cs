using EscMark.Diagrams.Abstractions;
using EscMark.Diagrams.Math;
using EscMark.Diagrams.Mermaid;

namespace EscMark.Diagrams;

internal sealed class DiagramRenderer : IDiagramRenderer
{
    private readonly MermaidDiagramDispatcher _mermaid;
    private readonly MathRenderer _math;

    public DiagramRenderer(MermaidDiagramDispatcher mermaid, MathRenderer math)
    {
        _mermaid = mermaid;
        _math = math;
    }

    public DiagramRenderResult Render(DiagramKind kind, string source, DiagramThemeColors theme)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(theme);

        if (string.IsNullOrWhiteSpace(source))
        {
            return new DiagramRenderResult.SyntaxError
            {
                Message = "Diagram source is empty."
            };
        }

        return kind switch
        {
            DiagramKind.Mermaid => _mermaid.Render(source, theme),
            DiagramKind.MathDisplay => _math.Render(source, theme),
            _ => new DiagramRenderResult.Unsupported
            {
                DiagramType = kind.ToString(),
                Reason = $"Diagram kind '{kind}' is not supported."
            }
        };
    }
}
