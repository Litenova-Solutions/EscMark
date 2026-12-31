using System.Globalization;
using EscMark.Diagrams.Abstractions;
using EscMark.Diagrams.Layout;
using EscMark.Diagrams.Svg;

namespace EscMark.Diagrams.Mermaid.Flowchart;

internal sealed class FlowchartRenderer
{
    private const double NodeFontSize = 13.0;
    private const double EdgeLabelFontSize = 11.5;

    private readonly SvgTextMeasurer _measurer = new();
    private readonly LayeredGraphLayout _layout = new();
    private readonly EdgeBorderClipper _clipper = new();

    public DiagramRenderResult Render(FlowchartDocument doc, DiagramThemeColors theme)
    {
        var layoutNodes = new List<GraphLayoutNode>(doc.Nodes.Count);
        foreach (var node in doc.Nodes)
        {
            var (w, h) = MeasureNode(node);
            node.Width = w;
            node.Height = h;
            layoutNodes.Add(new GraphLayoutNode
            {
                Id = node.Id,
                Width = w,
                Height = h,
                GroupId = node.SubgraphId
            });
        }

        var layoutEdges = new List<GraphLayoutEdge>(doc.Edges.Count);
        for (var i = 0; i < doc.Edges.Count; i++)
        {
            var edge = doc.Edges[i];
            var lw = edge.LabelLines is not null
                ? _measurer.MeasureMultiLineWidth(edge.LabelLines, EdgeLabelFontSize) + 14.0
                : 0;
            var lh = edge.LabelLines is not null
                ? _measurer.MeasureMultiLineHeight(edge.LabelLines.Count, EdgeLabelFontSize, 1.25) + 7.0
                : 0;
            layoutEdges.Add(new GraphLayoutEdge
            {
                Index = i,
                FromId = edge.FromId,
                ToId = edge.ToId,
                LabelWidth = lw,
                LabelHeight = lh
            });
        }

        var padding = doc.Subgraphs.Count > 0 ? 52.0 : 32.0;
        var layoutResult = _layout.Compute(layoutNodes, layoutEdges, doc.Direction, nodeSpacing: 46.0, layerSpacing: 68.0, padding: padding);

        var writer = new SvgCanvasWriter();
        var edgeColor = theme.TextSecondary;
        var thickEdgeColor = theme.AccentPrimary;
        writer.AddArrowMarker("fc-arrow", edgeColor);
        writer.AddArrowMarker("fc-arrow-thick", thickEdgeColor, 8.5);
        writer.AddCircleMarker("fc-circle", theme.Background, edgeColor);
        writer.AddCrossMarker("fc-cross", edgeColor);

        var maxRight = layoutResult.Width;
        var maxBottom = layoutResult.Height;

        // 1. Subgraphs (outermost first)
        var orderedSubgraphs = doc.Subgraphs.OrderBy(static sg => sg.Depth).ToList();
        foreach (var sg in orderedSubgraphs)
        {
            var bounds = ComputeSubgraphBounds(sg, layoutResult.Nodes);
            if (!bounds.HasValue)
            {
                continue;
            }

            var (sx, sy, sw, sh) = bounds.Value;
            maxRight = System.Math.Max(maxRight, sx + sw + 24.0);
            maxBottom = System.Math.Max(maxBottom, sy + sh + 24.0);

            var sgFill = theme.Surface.WithAlpha((byte)(theme.IsDark ? 110 : 140));
            writer.DrawRect(sx, sy, sw, sh, sgFill, theme.Border, 1.2, rx: 10.0, dashArray: "6 4");
            writer.DrawText(sx + 12.0, sy + 18.0, sg.Title, theme.TextSecondary, fontSize: 12.0, isBold: true);
        }

        // 2. Edges (behind nodes)
        var labelDraws = new List<(SvgPoint Point, IReadOnlyList<string> Lines)>();
        foreach (var le in layoutResult.Edges)
        {
            var edge = doc.Edges[le.Index];
            var fromNode = doc.NodeMap[edge.FromId];
            var toNode = doc.NodeMap[edge.ToId];
            var fromPos = layoutResult.Nodes[edge.FromId];
            var toPos = layoutResult.Nodes[edge.ToId];

            string pathData;
            SvgPoint labelPoint;
            if (string.Equals(edge.FromId, edge.ToId, StringComparison.Ordinal))
            {
                (pathData, labelPoint) = _clipper.BuildSelfLoop(fromPos.CenterX + (fromNode.Width / 2.0), fromPos.CenterY);
                maxRight = System.Math.Max(maxRight, fromPos.CenterX + (fromNode.Width / 2.0) + 56.0);
            }
            else
            {
                var start = ClipNodeBorder(fromNode, fromPos.CenterX, fromPos.CenterY, toPos.CenterX, toPos.CenterY);
                var end = ClipNodeBorder(toNode, toPos.CenterX, toPos.CenterY, fromPos.CenterX, fromPos.CenterY);
                (pathData, labelPoint) = _clipper.BuildCubicEdge(start, end, doc.Direction, le.IsReversed);
                if (le.IsReversed)
                {
                    maxRight = System.Math.Max(maxRight, labelPoint.X + 48.0);
                    maxBottom = System.Math.Max(maxBottom, labelPoint.Y + 32.0);
                }
            }

            var stroke = edge.Kind is FlowchartEdgeKind.ThickArrow or FlowchartEdgeKind.ThickLine ? thickEdgeColor : edgeColor;
            var strokeWidth = edge.Kind is FlowchartEdgeKind.ThickArrow or FlowchartEdgeKind.ThickLine ? 2.6 : 1.5;
            var dash = edge.Kind is FlowchartEdgeKind.DottedArrow or FlowchartEdgeKind.DottedLine ? "5 4" : null;
            string? markerStart = edge.Kind == FlowchartEdgeKind.BidirectionalArrow ? "fc-arrow" : null;
            string? markerEnd = edge.Kind switch
            {
                FlowchartEdgeKind.SolidArrow or FlowchartEdgeKind.DottedArrow or FlowchartEdgeKind.BidirectionalArrow => "fc-arrow",
                FlowchartEdgeKind.ThickArrow => "fc-arrow-thick",
                FlowchartEdgeKind.CircleArrow => "fc-circle",
                FlowchartEdgeKind.CrossArrow => "fc-cross",
                _ => null
            };

            writer.DrawPath(pathData, fill: null, stroke: stroke, strokeWidth: strokeWidth, dashArray: dash, markerStart: markerStart, markerEnd: markerEnd);

            if (edge.LabelLines is not null && edge.LabelLines.Count > 0)
            {
                labelDraws.Add((labelPoint, edge.LabelLines));
            }
        }

        // 3. Nodes
        foreach (var node in doc.Nodes)
        {
            var pos = layoutResult.Nodes[node.Id];
            var style = ResolveNodeStyle(node, doc, theme);
            DrawNodeShape(writer, node, pos.CenterX, pos.CenterY, style.Fill, style.Stroke, style.StrokeWidth);
            writer.DrawMultiLineText(pos.CenterX, pos.CenterY, node.Lines, style.Text, NodeFontSize, 1.32);
        }

        // 4. Edge label pills (on top of edges and nodes)
        foreach (var (point, lines) in labelDraws)
        {
            writer.DrawLabelPill(point.X, point.Y, lines, theme.Background, theme.Border, theme.TextPrimary, _measurer, EdgeLabelFontSize);
        }

        var widthPx = System.Math.Max(120, (int)System.Math.Ceiling(maxRight));
        var heightPx = System.Math.Max(80, (int)System.Math.Ceiling(maxBottom));
        var svg = writer.Build(widthPx, heightPx, theme.Background);

        return new DiagramRenderResult.Rendered
        {
            Svg = svg,
            WidthPx = widthPx,
            HeightPx = heightPx,
            DiagramType = "flowchart"
        };
    }

    private (double Width, double Height) MeasureNode(FlowchartNode node)
    {
        var tw = _measurer.MeasureMultiLineWidth(node.Lines, NodeFontSize);
        var th = _measurer.MeasureMultiLineHeight(node.Lines.Count, NodeFontSize, 1.32);

        return node.Shape switch
        {
            FlowchartShape.Diamond => (System.Math.Max(84, (tw + 32) * 1.42), System.Math.Max(60, (th + 22) * 1.45)),
            FlowchartShape.Circle => (System.Math.Max(52, System.Math.Sqrt((tw * tw) + (th * th)) + 26), System.Math.Max(52, System.Math.Sqrt((tw * tw) + (th * th)) + 26)),
            FlowchartShape.Hexagon => (System.Math.Max(82, tw + 46), System.Math.Max(42, th + 22)),
            FlowchartShape.Cylinder => (System.Math.Max(78, tw + 34), System.Math.Max(54, th + 32)),
            FlowchartShape.Parallelogram or FlowchartShape.ParallelogramAlt => (System.Math.Max(82, tw + 44), System.Math.Max(40, th + 22)),
            FlowchartShape.Subroutine => (System.Math.Max(86, tw + 44), System.Math.Max(40, th + 22)),
            _ => (System.Math.Max(76, tw + 32), System.Math.Max(40, th + 20))
        };
    }

    private SvgPoint ClipNodeBorder(FlowchartNode node, double cx, double cy, double targetX, double targetY)
    {
        return node.Shape switch
        {
            FlowchartShape.Diamond => _clipper.ClipToDiamond(cx, cy, node.Width, node.Height, targetX, targetY),
            FlowchartShape.Circle => _clipper.ClipToCircle(cx, cy, node.Width / 2.0, targetX, targetY),
            _ => _clipper.ClipToRect(cx, cy, node.Width, node.Height, targetX, targetY)
        };
    }

    private static (DiagramColor Fill, DiagramColor Stroke, DiagramColor Text, double StrokeWidth) ResolveNodeStyle(
        FlowchartNode node,
        FlowchartDocument doc,
        DiagramThemeColors theme)
    {
        var merged = new FlowchartStyleDef();
        if (node.InlineStyle is not null)
        {
            merged.MergeFrom(node.InlineStyle);
        }

        if (!string.IsNullOrEmpty(node.ClassName) && doc.ClassDefs.TryGetValue(node.ClassName, out var classDef))
        {
            merged.MergeFrom(classDef);
        }

        var defaultStroke = node.Shape == FlowchartShape.Diamond
            ? theme.AccentWarning
            : node.Shape == FlowchartShape.Circle
                ? theme.AccentPrimary
                : theme.Border;

        return (
            merged.Fill ?? theme.Surface,
            merged.Stroke ?? defaultStroke,
            merged.TextColor ?? theme.TextPrimary,
            merged.StrokeWidth ?? 1.5);
    }

    private static void DrawNodeShape(
        SvgCanvasWriter writer,
        FlowchartNode node,
        double cx,
        double cy,
        DiagramColor fill,
        DiagramColor stroke,
        double strokeWidth)
    {
        var w = node.Width;
        var h = node.Height;
        var x = cx - (w / 2.0);
        var y = cy - (h / 2.0);

        switch (node.Shape)
        {
            case FlowchartShape.Rounded:
                writer.DrawRect(x, y, w, h, fill, stroke, strokeWidth, rx: 10.0);
                break;

            case FlowchartShape.Stadium:
                writer.DrawRect(x, y, w, h, fill, stroke, strokeWidth, rx: h / 2.0);
                break;

            case FlowchartShape.Subroutine:
                writer.DrawRect(x, y, w, h, fill, stroke, strokeWidth, rx: 3.0);
                writer.DrawLine(x + 8.0, y, x + 8.0, y + h, stroke, strokeWidth);
                writer.DrawLine(x + w - 8.0, y, x + w - 8.0, y + h, stroke, strokeWidth);
                break;

            case FlowchartShape.Cylinder:
            {
                var ry = 8.0;
                var d = string.Create(CultureInfo.InvariantCulture,
                    $"M {SvgCanvasWriter.Fmt(x)} {SvgCanvasWriter.Fmt(y + ry)} A {SvgCanvasWriter.Fmt(w / 2.0)} {SvgCanvasWriter.Fmt(ry)} 0 0 1 {SvgCanvasWriter.Fmt(x + w)} {SvgCanvasWriter.Fmt(y + ry)} L {SvgCanvasWriter.Fmt(x + w)} {SvgCanvasWriter.Fmt(y + h - ry)} A {SvgCanvasWriter.Fmt(w / 2.0)} {SvgCanvasWriter.Fmt(ry)} 0 0 1 {SvgCanvasWriter.Fmt(x)} {SvgCanvasWriter.Fmt(y + h - ry)} Z");
                writer.DrawPath(d, fill, stroke, strokeWidth);
                var topArc = string.Create(CultureInfo.InvariantCulture,
                    $"M {SvgCanvasWriter.Fmt(x)} {SvgCanvasWriter.Fmt(y + ry)} A {SvgCanvasWriter.Fmt(w / 2.0)} {SvgCanvasWriter.Fmt(ry)} 0 0 0 {SvgCanvasWriter.Fmt(x + w)} {SvgCanvasWriter.Fmt(y + ry)}");
                writer.DrawPath(topArc, fill: null, stroke: stroke, strokeWidth: strokeWidth);
                break;
            }

            case FlowchartShape.Circle:
                writer.DrawCircle(cx, cy, w / 2.0, fill, stroke, strokeWidth);
                break;

            case FlowchartShape.Diamond:
                writer.DrawPolygon(
                [
                    new SvgPoint(cx, y),
                    new SvgPoint(x + w, cy),
                    new SvgPoint(cx, y + h),
                    new SvgPoint(x, cy)
                ], fill, stroke, strokeWidth);
                break;

            case FlowchartShape.Hexagon:
            {
                var inset = 14.0;
                writer.DrawPolygon(
                [
                    new SvgPoint(x + inset, y),
                    new SvgPoint(x + w - inset, y),
                    new SvgPoint(x + w, cy),
                    new SvgPoint(x + w - inset, y + h),
                    new SvgPoint(x + inset, y + h),
                    new SvgPoint(x, cy)
                ], fill, stroke, strokeWidth);
                break;
            }

            case FlowchartShape.Parallelogram:
            {
                var slant = 12.0;
                writer.DrawPolygon(
                [
                    new SvgPoint(x + slant, y),
                    new SvgPoint(x + w, y),
                    new SvgPoint(x + w - slant, y + h),
                    new SvgPoint(x, y + h)
                ], fill, stroke, strokeWidth);
                break;
            }

            case FlowchartShape.ParallelogramAlt:
            {
                var slant = 12.0;
                writer.DrawPolygon(
                [
                    new SvgPoint(x, y),
                    new SvgPoint(x + w - slant, y),
                    new SvgPoint(x + w, y + h),
                    new SvgPoint(x + slant, y + h)
                ], fill, stroke, strokeWidth);
                break;
            }

            default:
                writer.DrawRect(x, y, w, h, fill, stroke, strokeWidth, rx: 5.0);
                break;
        }
    }

    private static (double X, double Y, double Width, double Height)? ComputeSubgraphBounds(
        FlowchartSubgraph sg,
        IReadOnlyDictionary<string, GraphLayoutNode> nodes)
    {
        if (sg.NodeIds.Count == 0)
        {
            return null;
        }

        double minX = double.PositiveInfinity;
        double minY = double.PositiveInfinity;
        double maxX = double.NegativeInfinity;
        double maxY = double.NegativeInfinity;
        var found = false;

        foreach (var id in sg.NodeIds)
        {
            if (!nodes.TryGetValue(id, out var node))
            {
                continue;
            }

            found = true;
            minX = System.Math.Min(minX, node.CenterX - (node.Width / 2.0));
            minY = System.Math.Min(minY, node.CenterY - (node.Height / 2.0));
            maxX = System.Math.Max(maxX, node.CenterX + (node.Width / 2.0));
            maxY = System.Math.Max(maxY, node.CenterY + (node.Height / 2.0));
        }

        if (!found)
        {
            return null;
        }

        var pad = 18.0 + (sg.Depth > 0 ? 0.0 : 8.0);
        var topPad = 32.0 + (sg.Depth > 0 ? 0.0 : 8.0);
        return (minX - pad, minY - topPad, (maxX - minX) + (pad * 2.0), (maxY - minY) + topPad + pad);
    }
}
