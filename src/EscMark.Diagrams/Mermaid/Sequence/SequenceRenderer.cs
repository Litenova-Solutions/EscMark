using System.Globalization;
using EscMark.Diagrams.Abstractions;
using EscMark.Diagrams.Svg;

namespace EscMark.Diagrams.Mermaid.Sequence;

internal sealed class SequenceRenderer
{
    private const double HeaderHeight = 40.0;
    private const double ActorHeaderHeight = 56.0;
    private const double RowHeight = 44.0;
    private const double TopPadding = 24.0;
    private const double SidePadding = 32.0;

    private readonly SvgTextMeasurer _measurer = new();

    public DiagramRenderResult Render(SequenceDocument doc, DiagramThemeColors theme)
    {
        var hasActors = doc.Participants.Any(static p => p.IsActor);
        var topBoxHeight = hasActors ? ActorHeaderHeight : HeaderHeight;

        double maxBoxWidth = 100.0;
        foreach (var p in doc.Participants)
        {
            var tw = _measurer.MeasureWidth(p.Label, 13.0, isBold: true) + 30.0;
            p.BoxWidth = System.Math.Max(92.0, tw);
            if (p.BoxWidth > maxBoxWidth)
            {
                maxBoxWidth = p.BoxWidth;
            }
        }

        var gap = System.Math.Max(136.0, maxBoxWidth + 46.0);
        foreach (var msg in doc.Messages)
        {
            var labelWidth = _measurer.MeasureWidth(msg.Label, 12.0) + 28.0;
            var fromIdx = doc.ParticipantMap[msg.FromId].Index;
            var toIdx = doc.ParticipantMap[msg.ToId].Index;
            var span = System.Math.Abs(toIdx - fromIdx);
            if (span == 1 && labelWidth > gap)
            {
                gap = System.Math.Min(labelWidth, 260.0);
            }
        }

        var cursorX = SidePadding + (doc.Participants[0].BoxWidth / 2.0);
        for (var i = 0; i < doc.Participants.Count; i++)
        {
            var p = doc.Participants[i];
            if (i > 0)
            {
                cursorX += gap;
            }

            p.CenterX = cursorX;
        }

        var lifelineTop = TopPadding + topBoxHeight;
        var rowStartY = lifelineTop + 28.0;
        var totalRows = System.Math.Max(1, doc.TotalRows);
        var lifelineBottom = rowStartY + (totalRows * RowHeight) + 12.0;

        var rightMostX = doc.Participants[^1].CenterX + (doc.Participants[^1].BoxWidth / 2.0) + SidePadding + 42.0;
        var drawBottomHeaders = doc.TotalRows >= 4;
        var canvasHeight = lifelineBottom + (drawBottomHeaders ? topBoxHeight + 24.0 : 24.0);

        var writer = new SvgCanvasWriter();
        var lineColor = theme.TextSecondary;
        writer.AddArrowMarker("seq-arrow", lineColor);
        writer.AddOpenArrowMarker("seq-open", lineColor);
        writer.AddCrossMarker("seq-cross", theme.AccentDanger);

        // 1. Lifelines (behind everything)
        foreach (var p in doc.Participants)
        {
            writer.DrawLine(p.CenterX, lifelineTop, p.CenterX, lifelineBottom, theme.Border, 1.3, dashArray: "5 5");
        }

        // 2. Fragment frames (outermost first)
        var orderedFragments = doc.Fragments.OrderBy(static f => f.Depth).ToList();
        foreach (var frag in orderedFragments)
        {
            double minX = doc.Participants[0].CenterX - 46.0;
            double maxX = doc.Participants[^1].CenterX + 46.0;
            if (frag.ParticipantIds.Count > 0)
            {
                minX = frag.ParticipantIds.Min(id => doc.ParticipantMap[id].CenterX) - 52.0;
                maxX = frag.ParticipantIds.Max(id => doc.ParticipantMap[id].CenterX) + 52.0;
            }

            var inset = frag.Depth * 6.0;
            var fx = System.Math.Max(12.0, minX + inset);
            var fw = System.Math.Max(120.0, (maxX - minX) - (inset * 2.0));
            var fy = rowStartY + (frag.StartRow * RowHeight) - 24.0;
            var fh = ((frag.EndRow - frag.StartRow + 1) * RowHeight) + 12.0;
            rightMostX = System.Math.Max(rightMostX, fx + fw + 20.0);

            var fragFill = theme.AccentPrimary.WithAlpha((byte)(theme.IsDark ? 16 : 12));
            writer.DrawRect(fx, fy, fw, fh, fragFill, theme.Border, 1.2, rx: 3.0);

            // Corner pentagon tab badge
            var kwWidth = _measurer.MeasureWidth(frag.Keyword, 11.0, isBold: true) + 18.0;
            writer.DrawPolygon(
            [
                new SvgPoint(fx, fy),
                new SvgPoint(fx + kwWidth, fy),
                new SvgPoint(fx + kwWidth, fy + 14.0),
                new SvgPoint(fx + kwWidth - 7.0, fy + 20.0),
                new SvgPoint(fx, fy + 20.0)
            ], theme.Surface, theme.Border, 1.1);
            writer.DrawText(fx + 8.0, fy + 14.0, frag.Keyword, theme.AccentPrimary, 11.0, isBold: true);

            if (!string.IsNullOrEmpty(frag.Label))
            {
                writer.DrawText(fx + kwWidth + 8.0, fy + 14.0, $"[{frag.Label}]", theme.TextSecondary, 11.0);
            }

            foreach (var div in frag.Dividers)
            {
                var dy = rowStartY + (div.RowIndex * RowHeight) - 20.0;
                writer.DrawLine(fx, dy, fx + fw, dy, theme.Border, 1.0, dashArray: "5 4");
                var divText = string.IsNullOrEmpty(div.Label) ? div.Keyword : $"{div.Keyword} [{div.Label}]";
                writer.DrawText(fx + 10.0, dy + 13.0, divText, theme.TextSecondary, 10.5, isItalic: true);
            }
        }

        // 3. Activation bars
        foreach (var (pid, startRow, endRow) in doc.Activations)
        {
            var p = doc.ParticipantMap[pid];
            var ay = rowStartY + (startRow * RowHeight);
            var ah = System.Math.Max(18.0, (endRow - startRow) * RowHeight + 12.0);
            writer.DrawRect(p.CenterX - 5.0, ay - 6.0, 10.0, ah, theme.Surface, theme.AccentPrimary, 1.2, rx: 2.0);
        }

        // 4. Messages
        foreach (var msg in doc.Messages)
        {
            var from = doc.ParticipantMap[msg.FromId];
            var to = doc.ParticipantMap[msg.ToId];
            var y = rowStartY + (msg.RowIndex * RowHeight) + 12.0;

            var dash = msg.Kind is SequenceMessageKind.DottedArrow or SequenceMessageKind.DottedLine
                or SequenceMessageKind.DottedCross or SequenceMessageKind.DottedOpenArrow
                ? "5 4"
                : null;
            string? markerEnd = msg.Kind switch
            {
                SequenceMessageKind.SolidArrow or SequenceMessageKind.DottedArrow => "seq-arrow",
                SequenceMessageKind.SolidOpenArrow or SequenceMessageKind.DottedOpenArrow => "seq-open",
                SequenceMessageKind.SolidCross or SequenceMessageKind.DottedCross => "seq-cross",
                _ => null
            };

            if (string.Equals(msg.FromId, msg.ToId, StringComparison.Ordinal))
            {
                var loopW = 38.0;
                var loopH = 22.0;
                var d = string.Create(CultureInfo.InvariantCulture,
                    $"M {SvgCanvasWriter.Fmt(from.CenterX + 4.0)} {SvgCanvasWriter.Fmt(y - 6.0)} L {SvgCanvasWriter.Fmt(from.CenterX + loopW)} {SvgCanvasWriter.Fmt(y - 6.0)} L {SvgCanvasWriter.Fmt(from.CenterX + loopW)} {SvgCanvasWriter.Fmt(y + loopH - 6.0)} L {SvgCanvasWriter.Fmt(from.CenterX + 5.0)} {SvgCanvasWriter.Fmt(y + loopH - 6.0)}");
                writer.DrawPath(d, fill: null, stroke: lineColor, strokeWidth: 1.4, dashArray: dash, markerEnd: markerEnd);
                writer.DrawText(from.CenterX + loopW + 6.0, y + 8.0, msg.Label, theme.TextPrimary, 11.5);
                rightMostX = System.Math.Max(rightMostX, from.CenterX + loopW + _measurer.MeasureWidth(msg.Label, 11.5) + 28.0);
            }
            else
            {
                writer.DrawLine(from.CenterX, y, to.CenterX, y, lineColor, 1.45, dashArray: dash, markerEnd: markerEnd);
                var midX = (from.CenterX + to.CenterX) / 2.0;
                writer.DrawText(midX, y - 6.0, msg.Label, theme.TextPrimary, 12.0, anchor: "middle");
            }
        }

        // 5. Notes
        foreach (var note in doc.Notes)
        {
            var p1 = doc.ParticipantMap[note.FirstParticipantId];
            var p2 = doc.ParticipantMap[note.SecondParticipantId];
            var nw = System.Math.Max(90.0, _measurer.MeasureMultiLineWidth(note.Lines, 11.5) + 22.0);
            var nh = System.Math.Max(28.0, _measurer.MeasureMultiLineHeight(note.Lines.Count, 11.5, 1.25) + 10.0);
            var ny = rowStartY + (note.RowIndex * RowHeight) - 6.0;
            var nx = note.Placement switch
            {
                "left" => p1.CenterX - nw - 16.0,
                "right" => p1.CenterX + 16.0,
                _ => ((p1.CenterX + p2.CenterX) / 2.0) - (nw / 2.0)
            };

            nx = System.Math.Max(10.0, nx);
            rightMostX = System.Math.Max(rightMostX, nx + nw + 24.0);

            var noteFill = theme.AccentWarning.Blend(theme.Surface, theme.IsDark ? 0.78 : 0.85);
            writer.DrawRect(nx, ny, nw, nh, noteFill, theme.AccentWarning, 1.1, rx: 3.0);
            writer.DrawMultiLineText(nx + (nw / 2.0), ny + (nh / 2.0), note.Lines, theme.TextPrimary, 11.5, 1.25);
        }

        // 6. Participant headers (top and optional bottom)
        foreach (var p in doc.Participants)
        {
            DrawParticipantBox(writer, p, TopPadding, topBoxHeight, theme);
            if (drawBottomHeaders)
            {
                DrawParticipantBox(writer, p, lifelineBottom, topBoxHeight, theme);
            }
        }

        var widthPx = System.Math.Max(220, (int)System.Math.Ceiling(rightMostX));
        var heightPx = System.Math.Max(140, (int)System.Math.Ceiling(canvasHeight));
        var svg = writer.Build(widthPx, heightPx, theme.Background);

        return new DiagramRenderResult.Rendered
        {
            Svg = svg,
            WidthPx = widthPx,
            HeightPx = heightPx,
            DiagramType = "sequence"
        };
    }

    private static void DrawParticipantBox(SvgCanvasWriter writer, SequenceParticipant p, double topY, double boxHeight, DiagramThemeColors theme)
    {
        if (p.IsActor)
        {
            var cx = p.CenterX;
            writer.DrawCircle(cx, topY + 10.0, 6.5, theme.Surface, theme.AccentPrimary, 1.5);
            writer.DrawLine(cx, topY + 16.5, cx, topY + 29.0, theme.AccentPrimary, 1.5);
            writer.DrawLine(cx - 9.0, topY + 21.0, cx + 9.0, topY + 21.0, theme.AccentPrimary, 1.5);
            writer.DrawLine(cx, topY + 29.0, cx - 7.0, topY + 38.0, theme.AccentPrimary, 1.5);
            writer.DrawLine(cx, topY + 29.0, cx + 7.0, topY + 38.0, theme.AccentPrimary, 1.5);
            writer.DrawText(cx, topY + boxHeight - 6.0, p.Label, theme.TextPrimary, 12.5, anchor: "middle", isBold: true);
            return;
        }

        var x = p.CenterX - (p.BoxWidth / 2.0);
        writer.DrawRect(x, topY, p.BoxWidth, boxHeight, theme.Surface, theme.Border, 1.4, rx: 6.0);
        writer.DrawText(p.CenterX, topY + (boxHeight / 2.0), p.Label, theme.TextPrimary, 13.0, anchor: "middle", dominantBaseline: "central", isBold: true);
    }
}
