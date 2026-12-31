using EscMark.Diagrams.Abstractions;
using EscMark.Diagrams.Layout;
using EscMark.Diagrams.Svg;

namespace EscMark.Diagrams.Mermaid.Class;

internal sealed class ClassRenderer
{
    private const double MemberRowHeight = 20.0;
    private const double MemberFontSize = 11.5;

    private readonly SvgTextMeasurer _measurer = new();
    private readonly LayeredGraphLayout _layout = new();
    private readonly EdgeBorderClipper _clipper = new();

    public DiagramRenderResult Render(ClassDocument doc, DiagramThemeColors theme)
    {
        var layoutNodes = new List<GraphLayoutNode>(doc.Classes.Count);
        foreach (var cls in doc.Classes)
        {
            var titleW = _measurer.MeasureWidth(cls.Name, 13.0, isBold: true);
            var stereoW = string.IsNullOrEmpty(cls.Stereotype)
                ? 0
                : _measurer.MeasureWidth($"<<{cls.Stereotype}>>", 10.5);
            double maxMemberW = 0;
            foreach (var f in cls.Fields)
            {
                maxMemberW = System.Math.Max(maxMemberW, _measurer.MeasureWidth(f.Text, MemberFontSize, isMono: true));
            }

            foreach (var m in cls.Methods)
            {
                maxMemberW = System.Math.Max(maxMemberW, _measurer.MeasureWidth(m.Text, MemberFontSize, isMono: true));
            }

            cls.Width = System.Math.Max(136.0, System.Math.Max(System.Math.Max(titleW, stereoW), maxMemberW) + 28.0);
            cls.HeaderHeight = string.IsNullOrEmpty(cls.Stereotype) ? 32.0 : 46.0;

            var fieldsH = cls.Fields.Count > 0 ? (cls.Fields.Count * MemberRowHeight) + 10.0 : 12.0;
            var methodsH = cls.Methods.Count > 0 ? (cls.Methods.Count * MemberRowHeight) + 10.0 : 12.0;
            cls.Height = cls.HeaderHeight + fieldsH + methodsH;

            layoutNodes.Add(new GraphLayoutNode
            {
                Id = cls.Name,
                Width = cls.Width,
                Height = cls.Height
            });
        }

        var layoutEdges = new List<GraphLayoutEdge>(doc.Relations.Count);
        for (var i = 0; i < doc.Relations.Count; i++)
        {
            var rel = doc.Relations[i];
            layoutEdges.Add(new GraphLayoutEdge
            {
                Index = i,
                FromId = rel.FromId,
                ToId = rel.ToId,
                LabelWidth = string.IsNullOrEmpty(rel.Label) ? 0 : _measurer.MeasureWidth(rel.Label, 11.0) + 14.0,
                LabelHeight = string.IsNullOrEmpty(rel.Label) ? 0 : 18.0
            });
        }

        var layoutResult = _layout.Compute(layoutNodes, layoutEdges, LayoutDirection.TopDown, nodeSpacing: 52.0, layerSpacing: 76.0, padding: 36.0);

        var writer = new SvgCanvasWriter();
        var strokeColor = theme.TextSecondary;
        writer.AddHollowTriangleMarker("cls-inherit", theme.Background, strokeColor, 11.0);
        writer.AddDiamondMarker("cls-comp", strokeColor, strokeColor, 12.0);
        writer.AddDiamondMarker("cls-agg", theme.Background, strokeColor, 12.0);
        writer.AddOpenArrowMarker("cls-open", strokeColor, 9.5);

        // 1. Relations
        var labelDraws = new List<(SvgPoint Point, string Text)>();
        foreach (var le in layoutResult.Edges)
        {
            var rel = doc.Relations[le.Index];
            var fromCls = doc.ClassMap[rel.FromId];
            var toCls = doc.ClassMap[rel.ToId];
            var fromPos = layoutResult.Nodes[rel.FromId];
            var toPos = layoutResult.Nodes[rel.ToId];

            var start = _clipper.ClipToRect(fromPos.CenterX, fromPos.CenterY, fromCls.Width, fromCls.Height, toPos.CenterX, toPos.CenterY);
            var end = _clipper.ClipToRect(toPos.CenterX, toPos.CenterY, toCls.Width, toCls.Height, fromPos.CenterX, fromPos.CenterY);
            var (pathData, labelPoint) = _clipper.BuildCubicEdge(start, end, LayoutDirection.TopDown, le.IsReversed);

            var dash = rel.Kind is ClassRelationKind.Realization or ClassRelationKind.Dependency or ClassRelationKind.DashedLink
                ? "5 4"
                : null;
            var markerId = rel.Kind switch
            {
                ClassRelationKind.Inheritance or ClassRelationKind.Realization => "cls-inherit",
                ClassRelationKind.Composition => "cls-comp",
                ClassRelationKind.Aggregation => "cls-agg",
                ClassRelationKind.Association or ClassRelationKind.Dependency => "cls-open",
                _ => null
            };

            string? markerStart = rel.MarkerOnStart ? markerId : null;
            string? markerEnd = rel.MarkerOnStart ? null : markerId;
            writer.DrawPath(pathData, fill: null, stroke: strokeColor, strokeWidth: 1.45, dashArray: dash, markerStart: markerStart, markerEnd: markerEnd);

            if (!string.IsNullOrEmpty(rel.Label))
            {
                labelDraws.Add((labelPoint, rel.Label));
            }

            if (!string.IsNullOrEmpty(rel.FromCardinality))
            {
                var cx = start.X + ((end.X - start.X) * 0.14);
                var cy = start.Y + ((end.Y - start.Y) * 0.14) - 6.0;
                writer.DrawText(cx, cy, rel.FromCardinality, theme.TextSecondary, 10.5, anchor: "middle");
            }

            if (!string.IsNullOrEmpty(rel.ToCardinality))
            {
                var cx = end.X - ((end.X - start.X) * 0.14);
                var cy = end.Y - ((end.Y - start.Y) * 0.14) - 6.0;
                writer.DrawText(cx, cy, rel.ToCardinality, theme.TextSecondary, 10.5, anchor: "middle");
            }
        }

        // 2. Class boxes
        foreach (var cls in doc.Classes)
        {
            var pos = layoutResult.Nodes[cls.Name];
            var x = pos.CenterX - (cls.Width / 2.0);
            var y = pos.CenterY - (cls.Height / 2.0);

            writer.DrawRect(x, y, cls.Width, cls.Height, theme.Surface, theme.Border, 1.4, rx: 6.0);
            var headerFill = theme.AccentPrimary.Blend(theme.Surface, theme.IsDark ? 0.80 : 0.88);
            writer.DrawRect(x, y, cls.Width, cls.HeaderHeight, headerFill, theme.Border, 1.2, rx: 6.0);

            if (!string.IsNullOrEmpty(cls.Stereotype))
            {
                writer.DrawText(pos.CenterX, y + 14.0, $"<<{cls.Stereotype}>>", theme.AccentPrimary, 10.5, anchor: "middle", dominantBaseline: "central", isItalic: true);
                writer.DrawText(pos.CenterX, y + 31.0, cls.Name, theme.TextPrimary, 13.0, anchor: "middle", dominantBaseline: "central", isBold: true);
            }
            else
            {
                writer.DrawText(pos.CenterX, y + (cls.HeaderHeight / 2.0), cls.Name, theme.TextPrimary, 13.0, anchor: "middle", dominantBaseline: "central", isBold: true);
            }

            var fieldsTop = y + cls.HeaderHeight;
            var fieldsH = cls.Fields.Count > 0 ? (cls.Fields.Count * MemberRowHeight) + 10.0 : 12.0;
            for (var i = 0; i < cls.Fields.Count; i++)
            {
                writer.DrawText(
                    x + 12.0,
                    fieldsTop + 15.0 + (i * MemberRowHeight),
                    cls.Fields[i].Text,
                    theme.TextPrimary,
                    MemberFontSize,
                    dominantBaseline: "central",
                    fontFamily: SvgTextMeasurer.MonoFontFamily);
            }

            var methodsTop = fieldsTop + fieldsH;
            writer.DrawLine(x, methodsTop, x + cls.Width, methodsTop, theme.Border, 1.1);
            for (var i = 0; i < cls.Methods.Count; i++)
            {
                writer.DrawText(
                    x + 12.0,
                    methodsTop + 15.0 + (i * MemberRowHeight),
                    cls.Methods[i].Text,
                    theme.TextPrimary,
                    MemberFontSize,
                    dominantBaseline: "central",
                    fontFamily: SvgTextMeasurer.MonoFontFamily);
            }
        }

        // 3. Labels
        foreach (var (point, text) in labelDraws)
        {
            writer.DrawLabelPill(point.X, point.Y, [text], theme.Background, theme.Border, theme.TextPrimary, _measurer, 11.0);
        }

        var widthPx = System.Math.Max(180, (int)System.Math.Ceiling(layoutResult.Width));
        var heightPx = System.Math.Max(120, (int)System.Math.Ceiling(layoutResult.Height));
        var svg = writer.Build(widthPx, heightPx, theme.Background);

        return new DiagramRenderResult.Rendered
        {
            Svg = svg,
            WidthPx = widthPx,
            HeightPx = heightPx,
            DiagramType = "class"
        };
    }
}
