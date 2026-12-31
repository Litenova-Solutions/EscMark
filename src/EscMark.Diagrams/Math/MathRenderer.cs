using EscMark.Diagrams.Abstractions;
using EscMark.Diagrams.Svg;

namespace EscMark.Diagrams.Math;

internal sealed class MathRenderer
{
    private readonly MathParser _parser = new();

    public DiagramRenderResult Render(string source, DiagramThemeColors theme)
    {
        var box = _parser.Parse(source, fontSize: 22.0);
        if (box.Width <= 0 && box.TotalHeight <= 0)
        {
            return new DiagramRenderResult.SyntaxError
            {
                Message = "Display math expression produced no renderable symbols."
            };
        }

        var padX = 28.0;
        var padY = 20.0;
        var widthPx = System.Math.Max(80, (int)System.Math.Ceiling(box.Width + (padX * 2.0)));
        var heightPx = System.Math.Max(52, (int)System.Math.Ceiling(box.TotalHeight + (padY * 2.0)));

        var writer = new SvgCanvasWriter();
        var drawX = (widthPx - box.Width) / 2.0;
        var baselineY = padY + box.Ascent;
        box.Draw(writer, drawX, baselineY, theme);

        var svg = writer.Build(widthPx, heightPx, theme.Background);
        return new DiagramRenderResult.Rendered
        {
            Svg = svg,
            WidthPx = widthPx,
            HeightPx = heightPx,
            DiagramType = "math"
        };
    }
}
