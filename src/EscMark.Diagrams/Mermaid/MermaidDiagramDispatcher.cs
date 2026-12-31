using EscMark.Diagrams.Abstractions;
using EscMark.Diagrams.Mermaid.Class;
using EscMark.Diagrams.Mermaid.Er;
using EscMark.Diagrams.Mermaid.Flowchart;
using EscMark.Diagrams.Mermaid.Pie;
using EscMark.Diagrams.Mermaid.Sequence;
using EscMark.Diagrams.Mermaid.State;

namespace EscMark.Diagrams.Mermaid;

internal sealed class MermaidDiagramDispatcher
{
    private readonly MermaidTextHelper _text = new();
    private readonly FlowchartParser _flowchartParser;
    private readonly FlowchartRenderer _flowchartRenderer = new();
    private readonly SequenceParser _sequenceParser;
    private readonly SequenceRenderer _sequenceRenderer = new();
    private readonly StateParser _stateParser;
    private readonly StateRenderer _stateRenderer = new();
    private readonly ClassParser _classParser;
    private readonly ClassRenderer _classRenderer = new();
    private readonly ErParser _erParser;
    private readonly ErRenderer _erRenderer = new();
    private readonly PieParser _pieParser;
    private readonly PieRenderer _pieRenderer = new();

    public MermaidDiagramDispatcher()
    {
        _flowchartParser = new FlowchartParser(_text);
        _sequenceParser = new SequenceParser(_text);
        _stateParser = new StateParser(_text);
        _classParser = new ClassParser(_text);
        _erParser = new ErParser(_text);
        _pieParser = new PieParser(_text);
    }

    public DiagramRenderResult Render(string source, DiagramThemeColors theme)
    {
        var lines = _text.SplitLines(source);
        if (lines.Count == 0)
        {
            return new DiagramRenderResult.SyntaxError
            {
                Message = "Mermaid diagram contains no statements."
            };
        }

        var header = lines[0];
        var firstTokenEnd = header.IndexOfAny([' ', '\t', ':']);
        var headerKeyword = firstTokenEnd >= 0 ? header[..firstTokenEnd] : header;

        return headerKeyword.ToLowerInvariant() switch
        {
            "flowchart" or "graph" => RenderFlowchart(lines, theme),
            "sequencediagram" => RenderSequence(lines, theme),
            "statediagram" or "statediagram-v2" => RenderState(lines, theme),
            "classdiagram" => RenderClass(lines, theme),
            "erdiagram" => RenderEr(lines, theme),
            "pie" => RenderPie(lines, theme),
            _ => new DiagramRenderResult.Unsupported
            {
                DiagramType = headerKeyword,
                Reason = $"Mermaid diagram type '{headerKeyword}' is not supported by the native renderer."
            }
        };
    }

    private DiagramRenderResult RenderFlowchart(IReadOnlyList<string> lines, DiagramThemeColors theme)
    {
        var doc = _flowchartParser.Parse(lines);
        if (doc.Nodes.Count == 0)
        {
            return new DiagramRenderResult.SyntaxError
            {
                Message = "Flowchart contains no nodes."
            };
        }

        return _flowchartRenderer.Render(doc, theme);
    }

    private DiagramRenderResult RenderSequence(IReadOnlyList<string> lines, DiagramThemeColors theme)
    {
        var doc = _sequenceParser.Parse(lines);
        if (doc.Participants.Count == 0)
        {
            return new DiagramRenderResult.SyntaxError
            {
                Message = "Sequence diagram contains no participants."
            };
        }

        return _sequenceRenderer.Render(doc, theme);
    }

    private DiagramRenderResult RenderState(IReadOnlyList<string> lines, DiagramThemeColors theme)
    {
        var doc = _stateParser.Parse(lines);
        if (doc.States.Count == 0)
        {
            return new DiagramRenderResult.SyntaxError
            {
                Message = "State diagram contains no states."
            };
        }

        return _stateRenderer.Render(doc, theme);
    }

    private DiagramRenderResult RenderClass(IReadOnlyList<string> lines, DiagramThemeColors theme)
    {
        var doc = _classParser.Parse(lines);
        if (doc.Classes.Count == 0)
        {
            return new DiagramRenderResult.SyntaxError
            {
                Message = "Class diagram contains no classes."
            };
        }

        return _classRenderer.Render(doc, theme);
    }

    private DiagramRenderResult RenderEr(IReadOnlyList<string> lines, DiagramThemeColors theme)
    {
        var doc = _erParser.Parse(lines);
        if (doc.Entities.Count == 0)
        {
            return new DiagramRenderResult.SyntaxError
            {
                Message = "ER diagram contains no entities."
            };
        }

        return _erRenderer.Render(doc, theme);
    }

    private DiagramRenderResult RenderPie(IReadOnlyList<string> lines, DiagramThemeColors theme)
    {
        var doc = _pieParser.Parse(lines);
        if (doc.Slices.Count == 0)
        {
            return new DiagramRenderResult.SyntaxError
            {
                Message = "Pie chart contains no slices."
            };
        }

        return _pieRenderer.Render(doc, theme);
    }
}
