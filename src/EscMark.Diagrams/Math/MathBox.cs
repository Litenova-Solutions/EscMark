using System.Globalization;
using EscMark.Diagrams.Abstractions;
using EscMark.Diagrams.Svg;

namespace EscMark.Diagrams.Math;

internal sealed class MathBox
{
    public required double Width { get; init; }
    public required double Ascent { get; init; }
    public required double Descent { get; init; }
    public required Action<SvgCanvasWriter, double, double, DiagramThemeColors> DrawAction { get; init; }
    public bool IsBigOperator { get; init; }

    public double TotalHeight => Ascent + Descent;

    public void Draw(SvgCanvasWriter writer, double x, double baselineY, DiagramThemeColors theme)
    {
        DrawAction(writer, x, baselineY, theme);
    }

    public static MathBox Empty(double width = 0, double ascent = 0, double descent = 0)
    {
        return new MathBox
        {
            Width = width,
            Ascent = ascent,
            Descent = descent,
            DrawAction = static (_, _, _, _) => { }
        };
    }

    public static MathBox Glyph(
        string text,
        double fontSize,
        double width,
        bool isItalic = false,
        bool isBold = false,
        bool isBigOperator = false,
        bool useAccentColor = false)
    {
        var ascent = isBigOperator ? fontSize * 0.92 : fontSize * 0.78;
        var descent = isBigOperator ? fontSize * 0.34 : fontSize * 0.24;

        return new MathBox
        {
            Width = width,
            Ascent = ascent,
            Descent = descent,
            IsBigOperator = isBigOperator,
            DrawAction = (writer, x, baselineY, theme) =>
            {
                var color = useAccentColor ? theme.AccentPrimary : theme.TextPrimary;
                writer.DrawText(
                    x,
                    baselineY,
                    text,
                    color,
                    fontSize,
                    anchor: "start",
                    dominantBaseline: "alphabetic",
                    isBold: isBold,
                    isItalic: isItalic,
                    fontFamily: SvgTextMeasurer.MathFontFamily);
            }
        };
    }

    public static MathBox Horizontal(IReadOnlyList<MathBox> children, double gap = 0)
    {
        if (children.Count == 0)
        {
            return Empty();
        }

        double width = 0;
        double ascent = 0;
        double descent = 0;
        for (var i = 0; i < children.Count; i++)
        {
            var c = children[i];
            if (i > 0)
            {
                width += gap;
            }

            width += c.Width;
            ascent = System.Math.Max(ascent, c.Ascent);
            descent = System.Math.Max(descent, c.Descent);
        }

        return new MathBox
        {
            Width = width,
            Ascent = ascent,
            Descent = descent,
            DrawAction = (writer, x, baselineY, theme) =>
            {
                var cx = x;
                for (var i = 0; i < children.Count; i++)
                {
                    if (i > 0)
                    {
                        cx += gap;
                    }

                    children[i].Draw(writer, cx, baselineY, theme);
                    cx += children[i].Width;
                }
            }
        };
    }

    public static string Fmt(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
}
