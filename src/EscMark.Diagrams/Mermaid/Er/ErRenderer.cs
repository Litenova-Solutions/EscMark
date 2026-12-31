using EscMark.Diagrams.Abstractions;
using EscMark.Diagrams.Layout;
using EscMark.Diagrams.Svg;

namespace EscMark.Diagrams.Mermaid.Er;

internal sealed class ErRenderer
{
    private const double HeaderHeight = 32.0;
    private const double RowHeight = 22.0;
    private const double FontSize = 11.5;

    private readonly SvgTextMeasurer _measurer = new();
    private readonly LayeredGraphLayout _layout = new();
    private readonly EdgeBorderClipper _clipper = new();

    public DiagramRenderResult Render(ErDocument doc, DiagramThemeColors theme)
    {
        var layoutNodes = new List<GraphLayoutNode>(doc.Entities.Count);
        foreach (var entity in doc.Entities)
        {
            var titleW = _measurer.MeasureWidth(entity.Name, 13.0, isBold: true) + 28.0;
            double maxTypeW = 0;
            double maxNameW = 0;
            double maxKeyW = 0;
            foreach (var attr in entity.Attributes)
            {
                maxTypeW = System.Math.Max(maxTypeW, _measurer.MeasureWidth(attr.DataType, FontSize, isMono: true));
                maxNameW = System.Math.Max(maxNameW, _measurer.MeasureWidth(attr.Name, FontSize, isMono: true));
                if (!string.IsNullOrEmpty(attr.KeyFlags))
                {
                    maxKeyW = System.Math.Max(maxKeyW, _measurer.MeasureWidth(attr.KeyFlags, 10.0, isBold: true) + 12.0);
                }
            }

            var contentW = entity.Attributes.Count > 0
                ? maxTypeW + maxNameW + maxKeyW + 44.0
                : 0;
            entity.Width = System.Math.Max(130.0, System.Math.Max(titleW, contentW));
            entity.Height = HeaderHeight + (entity.Attributes.Count > 0 ? (entity.Attributes.Count * RowHeight) + 8.0 : 18.0);

            layoutNodes.Add(new GraphLayoutNode
            {
                Id = entity.Name,
                Width = entity.Width,
                Height = entity.Height
            });
        }

        var layoutEdges = new List<GraphLayoutEdge>(doc.Relationships.Count);
        for (var i = 0; i < doc.Relationships.Count; i++)
        {
            var rel = doc.Relationships[i];
            layoutEdges.Add(new GraphLayoutEdge
            {
                Index = i,
                FromId = rel.LeftEntity,
                ToId = rel.RightEntity,
                LabelWidth = string.IsNullOrEmpty(rel.Label) ? 0 : _measurer.MeasureWidth(rel.Label, 11.0) + 14.0,
                LabelHeight = string.IsNullOrEmpty(rel.Label) ? 0 : 18.0
            });
        }

        var layoutResult = _layout.Compute(layoutNodes, layoutEdges, LayoutDirection.LeftRight, nodeSpacing: 52.0, layerSpacing: 112.0, padding: 36.0);

        var writer = new SvgCanvasWriter();
        var strokeColor = theme.TextSecondary;
        RegisterCrowFootMarkers(writer, theme.Background, strokeColor);

        // 1. Relationships
        var labelDraws = new List<(SvgPoint Point, string Text)>();
        foreach (var le in layoutResult.Edges)
        {
            var rel = doc.Relationships[le.Index];
            var fromEnt = doc.EntityMap[rel.LeftEntity];
            var toEnt = doc.EntityMap[rel.RightEntity];
            var fromPos = layoutResult.Nodes[rel.LeftEntity];
            var toPos = layoutResult.Nodes[rel.RightEntity];

            var start = _clipper.ClipToRect(fromPos.CenterX, fromPos.CenterY, fromEnt.Width, fromEnt.Height, toPos.CenterX, toPos.CenterY);
            var end = _clipper.ClipToRect(toPos.CenterX, toPos.CenterY, toEnt.Width, toEnt.Height, fromPos.CenterX, fromPos.CenterY);
            var (pathData, labelPoint) = _clipper.BuildCubicEdge(start, end, LayoutDirection.LeftRight, le.IsReversed);

            var dash = rel.IsIdentifying ? null : "5 4";
            writer.DrawPath(
                pathData,
                fill: null,
                stroke: strokeColor,
                strokeWidth: 1.45,
                dashArray: dash,
                markerStart: GetMarkerId(rel.LeftCardinality),
                markerEnd: GetMarkerId(rel.RightCardinality));

            if (!string.IsNullOrEmpty(rel.Label))
            {
                labelDraws.Add((labelPoint, rel.Label));
            }
        }

        // 2. Entity tables
        foreach (var entity in doc.Entities)
        {
            var pos = layoutResult.Nodes[entity.Name];
            var x = pos.CenterX - (entity.Width / 2.0);
            var y = pos.CenterY - (entity.Height / 2.0);

            writer.DrawRect(x, y, entity.Width, entity.Height, theme.Surface, theme.Border, 1.4, rx: 6.0);
            var headerFill = theme.AccentSecondary.Blend(theme.Surface, theme.IsDark ? 0.78 : 0.86);
            writer.DrawRect(x, y, entity.Width, HeaderHeight, headerFill, theme.Border, 1.2, rx: 6.0);
            writer.DrawText(pos.CenterX, y + (HeaderHeight / 2.0), entity.Name, theme.TextPrimary, 13.0, anchor: "middle", dominantBaseline: "central", isBold: true);

            for (var i = 0; i < entity.Attributes.Count; i++)
            {
                var attr = entity.Attributes[i];
                var rowY = y + HeaderHeight + 4.0 + (i * RowHeight);
                if (i % 2 == 1)
                {
                    writer.DrawRect(x + 1.0, rowY, entity.Width - 2.0, RowHeight, theme.Background.WithAlpha(90));
                }

                var textY = rowY + (RowHeight / 2.0);
                writer.DrawText(x + 10.0, textY, attr.DataType, theme.AccentPrimary, FontSize, dominantBaseline: "central", fontFamily: SvgTextMeasurer.MonoFontFamily);

                var nameX = x + 16.0 + _measurer.MeasureWidth(attr.DataType, FontSize, isMono: true) + 6.0;
                writer.DrawText(nameX, textY, attr.Name, theme.TextPrimary, FontSize, dominantBaseline: "central", fontFamily: SvgTextMeasurer.MonoFontFamily);

                if (!string.IsNullOrEmpty(attr.KeyFlags))
                {
                    var badgeW = _measurer.MeasureWidth(attr.KeyFlags, 9.5, isBold: true) + 8.0;
                    var badgeX = x + entity.Width - badgeW - 8.0;
                    writer.DrawRect(badgeX, textY - 7.5, badgeW, 15.0, theme.AccentWarning.WithAlpha(55), theme.AccentWarning, 0.9, rx: 3.0);
                    writer.DrawText(badgeX + (badgeW / 2.0), textY, attr.KeyFlags, theme.AccentWarning, 9.5, anchor: "middle", dominantBaseline: "central", isBold: true);
                }
            }
        }

        // 3. Labels
        foreach (var (point, text) in labelDraws)
        {
            writer.DrawLabelPill(point.X, point.Y, [text], theme.Background, theme.Border, theme.TextPrimary, _measurer, 11.0);
        }

        var widthPx = System.Math.Max(200, (int)System.Math.Ceiling(layoutResult.Width));
        var heightPx = System.Math.Max(120, (int)System.Math.Ceiling(layoutResult.Height));
        var svg = writer.Build(widthPx, heightPx, theme.Background);

        return new DiagramRenderResult.Rendered
        {
            Svg = svg,
            WidthPx = widthPx,
            HeightPx = heightPx,
            DiagramType = "er"
        };
    }

    private static string GetMarkerId(ErCardinality cardinality)
    {
        return cardinality switch
        {
            ErCardinality.ExactlyOne => "er-one",
            ErCardinality.ZeroOrOne => "er-zero-one",
            ErCardinality.ZeroOrMore => "er-zero-many",
            ErCardinality.OneOrMore => "er-one-many",
            _ => "er-one"
        };
    }

    private static void RegisterCrowFootMarkers(SvgCanvasWriter writer, DiagramColor bg, DiagramColor stroke)
    {
        writer.AddMarker(new SvgMarkerDefinition
        {
            Id = "er-one",
            PathData = "M 12 2 L 12 14 M 16 2 L 16 14",
            ViewBoxWidth = 18,
            ViewBoxHeight = 16,
            RefX = 17,
            RefY = 8,
            MarkerWidth = 14,
            MarkerHeight = 14,
            Fill = bg,
            Stroke = stroke,
            StrokeWidth = 1.5
        });

        writer.AddMarker(new SvgMarkerDefinition
        {
            Id = "er-zero-one",
            PathData = "M 6 8 m -3.5 0 a 3.5 3.5 0 1 0 7 0 a 3.5 3.5 0 1 0 -7 0 M 14 2 L 14 14",
            ViewBoxWidth = 18,
            ViewBoxHeight = 16,
            RefX = 17,
            RefY = 8,
            MarkerWidth = 14,
            MarkerHeight = 14,
            Fill = bg,
            Stroke = stroke,
            StrokeWidth = 1.4
        });

        writer.AddMarker(new SvgMarkerDefinition
        {
            Id = "er-zero-many",
            PathData = "M 4 8 m -3 0 a 3 3 0 1 0 6 0 a 3 3 0 1 0 -6 0 M 17 2 L 9 8 L 17 14 M 9 8 L 17 8",
            ViewBoxWidth = 18,
            ViewBoxHeight = 16,
            RefX = 17,
            RefY = 8,
            MarkerWidth = 15,
            MarkerHeight = 14,
            Fill = bg,
            Stroke = stroke,
            StrokeWidth = 1.4
        });

        writer.AddMarker(new SvgMarkerDefinition
        {
            Id = "er-one-many",
            PathData = "M 6 2 L 6 14 M 17 2 L 9 8 L 17 14 M 9 8 L 17 8",
            ViewBoxWidth = 18,
            ViewBoxHeight = 16,
            RefX = 17,
            RefY = 8,
            MarkerWidth = 15,
            MarkerHeight = 14,
            Fill = bg,
            Stroke = stroke,
            StrokeWidth = 1.4
        });
    }
}
