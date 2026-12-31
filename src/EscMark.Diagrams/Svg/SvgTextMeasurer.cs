namespace EscMark.Diagrams.Svg;

internal sealed class SvgTextMeasurer
{
    public const string SansFontFamily = "DejaVu Sans, Noto Sans, sans-serif";
    public const string MonoFontFamily = "DejaVu Sans Mono, Noto Sans Mono, monospace";
    public const string MathFontFamily = "DejaVu Serif, Noto Serif, Georgia, serif";

    public double MeasureWidth(string text, double fontSize, bool isMono = false, bool isBold = false)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }

        double total = 0;
        foreach (var ch in text)
        {
            if (isMono)
            {
                total += 0.62;
                continue;
            }

            total += ch switch
            {
                ' ' => 0.30,
                'i' or 'l' or 'I' or '!' or '.' or ',' or ':' or ';' or '|' or '\'' => 0.30,
                'f' or 'j' or 'r' or 't' or '(' or ')' or '[' or ']' or '{' or '}' => 0.36,
                'm' or 'w' or 'M' or 'W' => 0.86,
                >= 'A' and <= 'Z' => 0.68,
                >= '0' and <= '9' => 0.58,
                '_' or '-' => 0.44,
                '+' or '=' or '<' or '>' or '*' or '~' => 0.60,
                _ => char.IsAscii(ch) ? 0.56 : 0.72
            };
        }

        var boldFactor = isBold ? 1.06 : 1.0;
        return total * fontSize * boldFactor;
    }

    public double MeasureMultiLineWidth(IReadOnlyList<string> lines, double fontSize, bool isMono = false, bool isBold = false)
    {
        double max = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            var width = MeasureWidth(lines[i], fontSize, isMono, isBold);
            if (width > max)
            {
                max = width;
            }
        }

        return max;
    }

    public double MeasureMultiLineHeight(int lineCount, double fontSize, double lineHeightRatio = 1.32)
    {
        return System.Math.Max(1, lineCount) * fontSize * lineHeightRatio;
    }
}
