using EscMark.Diagrams.Abstractions;
using EscMark.Diagrams.Layout;
using EscMark.Diagrams.Svg;

namespace EscMark.Diagrams.Mermaid.State;

internal sealed class StateRenderer
{
    private readonly SvgTextMeasurer _measurer = new();
    private readonly LayeredGraphLayout _layout = new();
    private readonly EdgeBorderClipper _clipper = new();

    public DiagramRenderResult Render(StateDocument doc, DiagramThemeColors theme)
    {
        var layoutNodes = new List<GraphLayoutNode>(doc.States.Count);
        foreach (var state in doc.States)
        {
            if (state.IsStart || state.IsEnd)
            {
                state.Width = 26.0;
                state.Height = 26.0;
            }
            else
            {
                var labelW = _measurer.MeasureWidth(state.Label, 13.0, isBold: true);
                var descLines = string.IsNullOrEmpty(state.Description)
                    ? []
                    : state.Description.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                var descW = descLines.Length > 0 ? _measurer.MeasureMultiLineWidth(descLines, 11.5) : 0;
                state.Width = System.Math.Max(94.0, System.Math.Max(labelW, descW) + 32.0);
                state.Height = descLines.Length > 0
                    ? 32.0 + _measurer.MeasureMultiLineHeight(descLines.Length, 11.5, 1.3) + 12.0
                    : 40.0;
            }

            layoutNodes.Add(new GraphLayoutNode
            {
                Id = state.Id,
                Width = state.Width,
                Height = state.Height,
                GroupId = state.ParentCompositeId
            });
        }

        var layoutEdges = new List<GraphLayoutEdge>(doc.Transitions.Count);
        for (var i = 0; i < doc.Transitions.Count; i++)
        {
            var t = doc.Transitions[i];
            layoutEdges.Add(new GraphLayoutEdge
            {
                Index = i,
                FromId = t.FromId,
                ToId = t.ToId,
                LabelWidth = string.IsNullOrEmpty(t.Label) ? 0 : _measurer.MeasureWidth(t.Label, 11.5) + 14.0,
                LabelHeight = string.IsNullOrEmpty(t.Label) ? 0 : 20.0
            });
        }

        var padding = doc.Composites.Count > 0 ? 52.0 : 32.0;
        var layoutResult = _layout.Compute(layoutNodes, layoutEdges, doc.Direction, nodeSpacing: 46.0, layerSpacing: 64.0, padding: padding);

        var writer = new SvgCanvasWriter();
        var edgeColor = theme.TextSecondary;
        writer.AddArrowMarker("st-arrow", edgeColor);

        var maxRight = layoutResult.Width;
        var maxBottom = layoutResult.Height;

        // 1. Composite frames
        var orderedComposites = doc.Composites.OrderBy(static c => c.Depth).ToList();
        foreach (var comp in orderedComposites)
        {
            if (comp.ChildIds.Count == 0)
            {
                continue;
            }

            double minX = double.PositiveInfinity;
            double minY = double.PositiveInfinity;
            double maxX = double.NegativeInfinity;
            double maxY = double.NegativeInfinity;
            var found = false;

            foreach (var childId in comp.ChildIds)
            {
                if (!layoutResult.Nodes.TryGetValue(childId, out var cn))
                {
                    continue;
                }

                found = true;
                minX = System.Math.Min(minX, cn.CenterX - (cn.Width / 2.0));
                minY = System.Math.Min(minY, cn.CenterY - (cn.Height / 2.0));
                maxX = System.Math.Max(maxX, cn.CenterX + (cn.Width / 2.0));
                maxY = System.Math.Max(maxY, cn.CenterY + (cn.Height / 2.0));
            }

            if (!found)
            {
                continue;
            }

            var pad = 20.0;
            var fx = minX - pad;
            var fy = minY - 34.0;
            var fw = (maxX - minX) + (pad * 2.0);
            var fh = (maxY - minY) + 34.0 + pad;
            maxRight = System.Math.Max(maxRight, fx + fw + 20.0);
            maxBottom = System.Math.Max(maxBottom, fy + fh + 20.0);

            writer.DrawRect(fx, fy, fw, fh, theme.Surface.WithAlpha(110), theme.Border, 1.4, rx: 10.0);
            writer.DrawLine(fx, fy + 26.0, fx + fw, fy + 26.0, theme.Border, 1.0);
            writer.DrawText(fx + (fw / 2.0), fy + 13.0, comp.Title, theme.TextPrimary, 12.5, anchor: "middle", dominantBaseline: "central", isBold: true);
        }

        // 2. Transitions
        var labels = new List<(SvgPoint Point, string Text)>();
        foreach (var le in layoutResult.Edges)
        {
            var trans = doc.Transitions[le.Index];
            var fromState = doc.StateMap[trans.FromId];
            var toState = doc.StateMap[trans.ToId];
            var fromPos = layoutResult.Nodes[trans.FromId];
            var toPos = layoutResult.Nodes[trans.ToId];

            string pathData;
            SvgPoint labelPoint;
            if (string.Equals(trans.FromId, trans.ToId, StringComparison.Ordinal))
            {
                (pathData, labelPoint) = _clipper.BuildSelfLoop(fromPos.CenterX + (fromState.Width / 2.0), fromPos.CenterY);
                maxRight = System.Math.Max(maxRight, fromPos.CenterX + (fromState.Width / 2.0) + 58.0);
            }
            else
            {
                var start = fromState.IsStart || fromState.IsEnd
                    ? _clipper.ClipToCircle(fromPos.CenterX, fromPos.CenterY, 12.0, toPos.CenterX, toPos.CenterY)
                    : _clipper.ClipToRect(fromPos.CenterX, fromPos.CenterY, fromState.Width, fromState.Height, toPos.CenterX, toPos.CenterY);
                var end = toState.IsStart || toState.IsEnd
                    ? _clipper.ClipToCircle(toPos.CenterX, toPos.CenterY, 13.0, fromPos.CenterX, fromPos.CenterY)
                    : _clipper.ClipToRect(toPos.CenterX, toPos.CenterY, toState.Width, toState.Height, fromPos.CenterX, fromPos.CenterY);
                (pathData, labelPoint) = _clipper.BuildCubicEdge(start, end, doc.Direction, le.IsReversed);
            }

            writer.DrawPath(pathData, fill: null, stroke: edgeColor, strokeWidth: 1.5, markerEnd: "st-arrow");
            if (!string.IsNullOrEmpty(trans.Label))
            {
                labels.Add((labelPoint, trans.Label));
            }
        }

        // 3. States
        foreach (var state in doc.States)
        {
            var pos = layoutResult.Nodes[state.Id];
            if (state.IsStart)
            {
                writer.DrawCircle(pos.CenterX, pos.CenterY, 10.5, theme.TextPrimary);
                continue;
            }

            if (state.IsEnd)
            {
                writer.DrawCircle(pos.CenterX, pos.CenterY, 12.0, theme.Background, theme.TextPrimary, 1.8);
                writer.DrawCircle(pos.CenterX, pos.CenterY, 7.0, theme.TextPrimary);
                continue;
            }

            var x = pos.CenterX - (state.Width / 2.0);
            var y = pos.CenterY - (state.Height / 2.0);
            writer.DrawRect(x, y, state.Width, state.Height, theme.Surface, theme.AccentPrimary, 1.5, rx: 10.0);

            if (string.IsNullOrEmpty(state.Description))
            {
                writer.DrawText(pos.CenterX, pos.CenterY, state.Label, theme.TextPrimary, 13.0, anchor: "middle", dominantBaseline: "central", isBold: true);
            }
            else
            {
                writer.DrawText(pos.CenterX, y + 15.0, state.Label, theme.TextPrimary, 12.5, anchor: "middle", dominantBaseline: "central", isBold: true);
                writer.DrawLine(x, y + 29.0, x + state.Width, y + 29.0, theme.Border, 1.0);
                var descLines = state.Description.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                writer.DrawMultiLineText(pos.CenterX, y + 29.0 + ((state.Height - 29.0) / 2.0), descLines, theme.TextSecondary, 11.5, 1.3);
            }
        }

        // 4. Transition labels
        foreach (var (point, text) in labels)
        {
            writer.DrawLabelPill(point.X, point.Y, [text], theme.Background, theme.Border, theme.TextPrimary, _measurer, 11.5);
        }

        var widthPx = System.Math.Max(140, (int)System.Math.Ceiling(maxRight));
        var heightPx = System.Math.Max(100, (int)System.Math.Ceiling(maxBottom));
        var svg = writer.Build(widthPx, heightPx, theme.Background);

        return new DiagramRenderResult.Rendered
        {
            Svg = svg,
            WidthPx = widthPx,
            HeightPx = heightPx,
            DiagramType = "state"
        };
    }
}
