using System.Globalization;
using EscMark.Diagrams.Svg;

namespace EscMark.Diagrams.Layout;

internal sealed class EdgeBorderClipper
{
    public SvgPoint ClipToRect(double cx, double cy, double width, double height, double targetX, double targetY)
    {
        var dx = targetX - cx;
        var dy = targetY - cy;
        if (System.Math.Abs(dx) < 0.001 && System.Math.Abs(dy) < 0.001)
        {
            return new SvgPoint(cx, cy);
        }

        var hw = width / 2.0;
        var hh = height / 2.0;
        var sx = System.Math.Abs(dx) > 0.0001 ? hw / System.Math.Abs(dx) : double.PositiveInfinity;
        var sy = System.Math.Abs(dy) > 0.0001 ? hh / System.Math.Abs(dy) : double.PositiveInfinity;
        var scale = System.Math.Min(sx, sy);
        return new SvgPoint(cx + (dx * scale), cy + (dy * scale));
    }

    public SvgPoint ClipToCircle(double cx, double cy, double radius, double targetX, double targetY)
    {
        var dx = targetX - cx;
        var dy = targetY - cy;
        var dist = System.Math.Sqrt((dx * dx) + (dy * dy));
        if (dist < 0.001)
        {
            return new SvgPoint(cx, cy - radius);
        }

        return new SvgPoint(cx + (dx / dist * radius), cy + (dy / dist * radius));
    }

    public SvgPoint ClipToDiamond(double cx, double cy, double width, double height, double targetX, double targetY)
    {
        var dx = targetX - cx;
        var dy = targetY - cy;
        if (System.Math.Abs(dx) < 0.001 && System.Math.Abs(dy) < 0.001)
        {
            return new SvgPoint(cx, cy);
        }

        var hw = width / 2.0;
        var hh = height / 2.0;
        var denom = (System.Math.Abs(dx) / hw) + (System.Math.Abs(dy) / hh);
        if (denom < 0.0001)
        {
            return new SvgPoint(cx, cy);
        }

        var scale = 1.0 / denom;
        return new SvgPoint(cx + (dx * scale), cy + (dy * scale));
    }

    public (string PathData, SvgPoint LabelPoint) BuildCubicEdge(
        SvgPoint start,
        SvgPoint end,
        LayoutDirection direction,
        bool isReversed)
    {
        var isHorizontal = direction is LayoutDirection.LeftRight or LayoutDirection.RightLeft;

        if (isReversed)
        {
            var midX = (start.X + end.X) / 2.0;
            var midY = (start.Y + end.Y) / 2.0;
            if (isHorizontal)
            {
                var bend = System.Math.Max(46.0, System.Math.Abs(end.X - start.X) * 0.25);
                var cy = System.Math.Min(start.Y, end.Y) - bend;
                var d = string.Create(CultureInfo.InvariantCulture,
                    $"M {SvgCanvasWriter.Fmt(start.X)} {SvgCanvasWriter.Fmt(start.Y)} C {SvgCanvasWriter.Fmt(start.X)} {SvgCanvasWriter.Fmt(cy)}, {SvgCanvasWriter.Fmt(end.X)} {SvgCanvasWriter.Fmt(cy)}, {SvgCanvasWriter.Fmt(end.X)} {SvgCanvasWriter.Fmt(end.Y)}");
                var label = new SvgPoint(midX, (0.25 * start.Y) + (0.75 * cy) + (0.25 * end.Y) - (0.25 * cy));
                label = new SvgPoint(midX, EvaluateCubic(start.Y, cy, cy, end.Y, 0.5));
                return (d, label);
            }
            else
            {
                var bend = System.Math.Max(46.0, System.Math.Abs(end.Y - start.Y) * 0.25);
                var cx = System.Math.Max(start.X, end.X) + bend;
                var d = string.Create(CultureInfo.InvariantCulture,
                    $"M {SvgCanvasWriter.Fmt(start.X)} {SvgCanvasWriter.Fmt(start.Y)} C {SvgCanvasWriter.Fmt(cx)} {SvgCanvasWriter.Fmt(start.Y)}, {SvgCanvasWriter.Fmt(cx)} {SvgCanvasWriter.Fmt(end.Y)}, {SvgCanvasWriter.Fmt(end.X)} {SvgCanvasWriter.Fmt(end.Y)}");
                var label = new SvgPoint(EvaluateCubic(start.X, cx, cx, end.X, 0.5), midY);
                return (d, label);
            }
        }

        double c1x;
        double c1y;
        double c2x;
        double c2y;
        if (isHorizontal)
        {
            var dx = (end.X - start.X) * 0.5;
            c1x = start.X + dx;
            c1y = start.Y;
            c2x = end.X - dx;
            c2y = end.Y;
        }
        else
        {
            var dy = (end.Y - start.Y) * 0.5;
            c1x = start.X;
            c1y = start.Y + dy;
            c2x = end.X;
            c2y = end.Y - dy;
        }

        var path = string.Create(CultureInfo.InvariantCulture,
            $"M {SvgCanvasWriter.Fmt(start.X)} {SvgCanvasWriter.Fmt(start.Y)} C {SvgCanvasWriter.Fmt(c1x)} {SvgCanvasWriter.Fmt(c1y)}, {SvgCanvasWriter.Fmt(c2x)} {SvgCanvasWriter.Fmt(c2y)}, {SvgCanvasWriter.Fmt(end.X)} {SvgCanvasWriter.Fmt(end.Y)}");
        var mid = new SvgPoint(
            EvaluateCubic(start.X, c1x, c2x, end.X, 0.5),
            EvaluateCubic(start.Y, c1y, c2y, end.Y, 0.5));
        return (path, mid);
    }

    public (string PathData, SvgPoint LabelPoint) BuildSelfLoop(double rightX, double centerY, double loopSize = 36.0)
    {
        var startY = centerY - 10.0;
        var endY = centerY + 10.0;
        var cpX = rightX + loopSize;
        var path = string.Create(CultureInfo.InvariantCulture,
            $"M {SvgCanvasWriter.Fmt(rightX)} {SvgCanvasWriter.Fmt(startY)} C {SvgCanvasWriter.Fmt(cpX)} {SvgCanvasWriter.Fmt(startY - 22)}, {SvgCanvasWriter.Fmt(cpX)} {SvgCanvasWriter.Fmt(endY + 22)}, {SvgCanvasWriter.Fmt(rightX)} {SvgCanvasWriter.Fmt(endY)}");
        return (path, new SvgPoint(rightX + (loopSize * 0.85), centerY));
    }

    private static double EvaluateCubic(double p0, double p1, double p2, double p3, double t)
    {
        var mt = 1.0 - t;
        return (mt * mt * mt * p0) + (3.0 * mt * mt * t * p1) + (3.0 * mt * t * t * p2) + (t * t * t * p3);
    }
}
