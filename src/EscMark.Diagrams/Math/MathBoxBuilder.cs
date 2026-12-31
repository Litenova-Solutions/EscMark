using System.Globalization;
using EscMark.Diagrams.Abstractions;
using EscMark.Diagrams.Svg;

namespace EscMark.Diagrams.Math;

internal sealed class MathBoxBuilder
{
    public MathBox BuildFraction(MathBox numerator, MathBox denominator, double fontSize)
    {
        var padX = fontSize * 0.28;
        var innerW = System.Math.Max(numerator.Width, denominator.Width);
        var width = innerW + (padX * 2.0);
        var axisOffset = fontSize * 0.28;
        var gap = fontSize * 0.18;

        var ascent = axisOffset + gap + numerator.Descent + numerator.Ascent;
        var descent = System.Math.Max(0, (gap + denominator.Ascent + denominator.Descent) - axisOffset);

        return new MathBox
        {
            Width = width,
            Ascent = ascent,
            Descent = descent,
            DrawAction = (writer, x, baselineY, theme) =>
            {
                var barY = baselineY - axisOffset;
                var numX = x + ((width - numerator.Width) / 2.0);
                var numBaseline = barY - gap - numerator.Descent;
                numerator.Draw(writer, numX, numBaseline, theme);

                writer.DrawLine(x + 1.0, barY, x + width - 1.0, barY, theme.TextPrimary, System.Math.Max(1.1, fontSize * 0.065), lineCap: "butt");

                var denX = x + ((width - denominator.Width) / 2.0);
                var denBaseline = barY + gap + denominator.Ascent;
                denominator.Draw(writer, denX, denBaseline, theme);
            }
        };
    }

    public MathBox BuildRadical(MathBox radicand, MathBox? indexBox, double fontSize)
    {
        var radicalW = fontSize * 0.62;
        var topGap = fontSize * 0.16;
        var endPad = fontSize * 0.18;
        var indexPad = indexBox is not null ? System.Math.Max(0, indexBox.Width - (radicalW * 0.45)) : 0;

        var ascent = radicand.Ascent + topGap + 2.0;
        var descent = radicand.Descent + 1.5;
        var width = indexPad + radicalW + radicand.Width + endPad;

        return new MathBox
        {
            Width = width,
            Ascent = ascent,
            Descent = descent,
            DrawAction = (writer, x, baselineY, theme) =>
            {
                var startX = x + indexPad;
                var topY = baselineY - radicand.Ascent - topGap;
                var bottomY = baselineY + radicand.Descent;
                var midY = baselineY - (radicand.Ascent * 0.12);
                var kneeX = startX + (radicalW * 0.32);
                var valleyX = startX + (radicalW * 0.56);
                var riseX = startX + radicalW;
                var endX = width + x;

                var d = string.Create(CultureInfo.InvariantCulture,
                    $"M {MathBox.Fmt(startX)} {MathBox.Fmt(midY)} L {MathBox.Fmt(kneeX)} {MathBox.Fmt(midY - 2.0)} L {MathBox.Fmt(valleyX)} {MathBox.Fmt(bottomY)} L {MathBox.Fmt(riseX)} {MathBox.Fmt(topY)} L {MathBox.Fmt(endX)} {MathBox.Fmt(topY)}");
                writer.DrawPath(d, fill: null, stroke: theme.TextPrimary, strokeWidth: System.Math.Max(1.15, fontSize * 0.065), lineJoin: "miter");

                if (indexBox is not null)
                {
                    var ix = x + System.Math.Max(0, (indexPad + (radicalW * 0.34)) - indexBox.Width);
                    var iy = midY - 5.0;
                    indexBox.Draw(writer, ix, iy, theme);
                }

                radicand.Draw(writer, riseX + 2.0, baselineY, theme);
            }
        };
    }

    public MathBox BuildScripts(MathBox baseBox, MathBox? subBox, MathBox? supBox, double fontSize)
    {
        if (subBox is null && supBox is null)
        {
            return baseBox;
        }

        if (baseBox.IsBigOperator)
        {
            var maxW = baseBox.Width;
            if (subBox is not null)
            {
                maxW = System.Math.Max(maxW, subBox.Width);
            }

            if (supBox is not null)
            {
                maxW = System.Math.Max(maxW, supBox.Width);
            }

            var supGap = fontSize * 0.16;
            var subGap = fontSize * 0.16;
            var ascent = baseBox.Ascent + (supBox is not null ? supGap + supBox.TotalHeight : 0);
            var descent = baseBox.Descent + (subBox is not null ? subGap + subBox.TotalHeight : 0);

            return new MathBox
            {
                Width = maxW + 4.0,
                Ascent = ascent,
                Descent = descent,
                DrawAction = (writer, x, baselineY, theme) =>
                {
                    var centerX = x + ((maxW + 4.0) / 2.0);
                    baseBox.Draw(writer, centerX - (baseBox.Width / 2.0), baselineY, theme);

                    if (supBox is not null)
                    {
                        var sy = baselineY - baseBox.Ascent - supGap - supBox.Descent;
                        supBox.Draw(writer, centerX - (supBox.Width / 2.0), sy, theme);
                    }

                    if (subBox is not null)
                    {
                        var subY = baselineY + baseBox.Descent + subGap + subBox.Ascent;
                        subBox.Draw(writer, centerX - (subBox.Width / 2.0), subY, theme);
                    }
                }
            };
        }

        var scriptW = System.Math.Max(subBox?.Width ?? 0, supBox?.Width ?? 0);
        var supShift = System.Math.Max(baseBox.Ascent * 0.56, fontSize * 0.42);
        var subShift = System.Math.Max(baseBox.Descent * 0.55, fontSize * 0.24);

        var totalAscent = baseBox.Ascent;
        var totalDescent = baseBox.Descent;
        if (supBox is not null)
        {
            totalAscent = System.Math.Max(totalAscent, supShift + supBox.Ascent);
        }

        if (subBox is not null)
        {
            totalDescent = System.Math.Max(totalDescent, subShift + subBox.Descent);
        }

        return new MathBox
        {
            Width = baseBox.Width + scriptW + 1.5,
            Ascent = totalAscent,
            Descent = totalDescent,
            DrawAction = (writer, x, baselineY, theme) =>
            {
                baseBox.Draw(writer, x, baselineY, theme);
                var sx = x + baseBox.Width + 1.0;
                if (supBox is not null)
                {
                    supBox.Draw(writer, sx, baselineY - supShift, theme);
                }

                if (subBox is not null)
                {
                    subBox.Draw(writer, sx, baselineY + subShift, theme);
                }
            }
        };
    }

    public MathBox BuildDelimited(MathBox inner, string leftDelim, string rightDelim, double fontSize)
    {
        var h = System.Math.Max(inner.TotalHeight + 4.0, fontSize * 1.15);
        var hasLeft = !string.IsNullOrEmpty(leftDelim) && !string.Equals(leftDelim, ".", StringComparison.Ordinal);
        var hasRight = !string.IsNullOrEmpty(rightDelim) && !string.Equals(rightDelim, ".", StringComparison.Ordinal);
        var leftW = hasLeft ? GetDelimiterWidth(leftDelim, h) : 0;
        var rightW = hasRight ? GetDelimiterWidth(rightDelim, h) : 0;
        var pad = 3.0;
        var totalW = leftW + rightW + inner.Width + (hasLeft ? pad : 0) + (hasRight ? pad : 0);

        return new MathBox
        {
            Width = totalW,
            Ascent = System.Math.Max(inner.Ascent + 2.0, fontSize * 0.8),
            Descent = System.Math.Max(inner.Descent + 2.0, fontSize * 0.25),
            DrawAction = (writer, x, baselineY, theme) =>
            {
                var topY = baselineY - inner.Ascent - 2.0;
                var botY = baselineY + inner.Descent + 2.0;
                var cx = x;
                if (hasLeft)
                {
                    DrawDelimiter(writer, leftDelim, cx, topY, botY, leftW, theme);
                    cx += leftW + pad;
                }

                inner.Draw(writer, cx, baselineY, theme);
                cx += inner.Width;
                if (hasRight)
                {
                    cx += pad;
                    DrawDelimiter(writer, rightDelim, cx, topY, botY, rightW, theme);
                }
            }
        };
    }

    public MathBox BuildMatrix(IReadOnlyList<IReadOnlyList<MathBox>> rows, string envName, double fontSize)
    {
        if (rows.Count == 0)
        {
            return MathBox.Empty();
        }

        var colCount = 0;
        foreach (var row in rows)
        {
            if (row.Count > colCount)
            {
                colCount = row.Count;
            }
        }

        var colWidths = new double[colCount];
        var rowAscents = new double[rows.Count];
        var rowDescents = new double[rows.Count];

        for (var r = 0; r < rows.Count; r++)
        {
            var row = rows[r];
            rowAscents[r] = fontSize * 0.78;
            rowDescents[r] = fontSize * 0.24;
            for (var c = 0; c < row.Count; c++)
            {
                colWidths[c] = System.Math.Max(colWidths[c], row[c].Width);
                rowAscents[r] = System.Math.Max(rowAscents[r], row[c].Ascent);
                rowDescents[r] = System.Math.Max(rowDescents[r], row[c].Descent);
            }
        }

        var colGap = fontSize * 0.95;
        var rowGap = fontSize * 0.42;
        double totalW = 0;
        for (var c = 0; c < colCount; c++)
        {
            if (c > 0)
            {
                totalW += colGap;
            }

            totalW += colWidths[c];
        }

        double totalH = 0;
        for (var r = 0; r < rows.Count; r++)
        {
            if (r > 0)
            {
                totalH += rowGap;
            }

            totalH += rowAscents[r] + rowDescents[r];
        }

        var axisOffset = fontSize * 0.28;
        var innerAscent = (totalH / 2.0) + axisOffset;
        var innerDescent = (totalH / 2.0) - axisOffset;

        var alignLeft = string.Equals(envName, "cases", StringComparison.Ordinal);

        var gridBox = new MathBox
        {
            Width = totalW + 8.0,
            Ascent = innerAscent,
            Descent = innerDescent,
            DrawAction = (writer, x, baselineY, theme) =>
            {
                var yCursor = baselineY - innerAscent;
                for (var r = 0; r < rows.Count; r++)
                {
                    var rowBaseline = yCursor + rowAscents[r];
                    var xCursor = x + 4.0;
                    for (var c = 0; c < rows[r].Count; c++)
                    {
                        var cell = rows[r][c];
                        var cellX = alignLeft
                            ? xCursor
                            : xCursor + ((colWidths[c] - cell.Width) / 2.0);
                        cell.Draw(writer, cellX, rowBaseline, theme);
                        xCursor += colWidths[c] + colGap;
                    }

                    yCursor += rowAscents[r] + rowDescents[r] + rowGap;
                }
            }
        };

        return envName switch
        {
            "pmatrix" => BuildDelimited(gridBox, "(", ")", fontSize),
            "bmatrix" => BuildDelimited(gridBox, "[", "]", fontSize),
            "Bmatrix" => BuildDelimited(gridBox, "{", "}", fontSize),
            "vmatrix" => BuildDelimited(gridBox, "|", "|", fontSize),
            "cases" => BuildDelimited(gridBox, "{", string.Empty, fontSize),
            _ => gridBox
        };
    }

    public MathBox BuildAccent(MathBox inner, string accent, double fontSize)
    {
        var extra = fontSize * 0.34;
        var isBelow = string.Equals(accent, "underline", StringComparison.Ordinal);

        return new MathBox
        {
            Width = inner.Width,
            Ascent = isBelow ? inner.Ascent : inner.Ascent + extra,
            Descent = isBelow ? inner.Descent + extra * 0.65 : inner.Descent,
            DrawAction = (writer, x, baselineY, theme) =>
            {
                inner.Draw(writer, x, baselineY, theme);
                var topY = baselineY - inner.Ascent - 3.0;
                var botY = baselineY + inner.Descent + 3.0;
                var midX = x + (inner.Width / 2.0);
                var sw = System.Math.Max(1.0, fontSize * 0.06);

                switch (accent)
                {
                    case "bar" or "overline":
                        writer.DrawLine(x, topY, x + inner.Width, topY, theme.TextPrimary, sw);
                        break;
                    case "underline":
                        writer.DrawLine(x, botY, x + inner.Width, botY, theme.TextPrimary, sw);
                        break;
                    case "hat":
                    {
                        var hw = System.Math.Min(inner.Width * 0.48, 8.0);
                        var d = string.Create(CultureInfo.InvariantCulture,
                            $"M {MathBox.Fmt(midX - hw)} {MathBox.Fmt(topY + 2.0)} L {MathBox.Fmt(midX)} {MathBox.Fmt(topY - 3.0)} L {MathBox.Fmt(midX + hw)} {MathBox.Fmt(topY + 2.0)}");
                        writer.DrawPath(d, null, theme.TextPrimary, sw);
                        break;
                    }
                    case "vec":
                    {
                        var arrowY = topY - 1.0;
                        writer.DrawLine(x + 1.0, arrowY, x + inner.Width - 1.0, arrowY, theme.TextPrimary, sw);
                        var d = string.Create(CultureInfo.InvariantCulture,
                            $"M {MathBox.Fmt(x + inner.Width - 4.5)} {MathBox.Fmt(arrowY - 3.0)} L {MathBox.Fmt(x + inner.Width - 0.5)} {MathBox.Fmt(arrowY)} L {MathBox.Fmt(x + inner.Width - 4.5)} {MathBox.Fmt(arrowY + 3.0)}");
                        writer.DrawPath(d, null, theme.TextPrimary, sw);
                        break;
                    }
                }
            }
        };
    }

    private static double GetDelimiterWidth(string delim, double height)
    {
        return delim switch
        {
            "|" => 6.0,
            "(" or ")" => System.Math.Clamp(height * 0.16, 7.0, 14.0),
            "[" or "]" => System.Math.Clamp(height * 0.14, 7.0, 11.0),
            "{" or "}" => System.Math.Clamp(height * 0.19, 9.0, 16.0),
            _ => 8.0
        };
    }

    private static void DrawDelimiter(SvgCanvasWriter writer, string delim, double x, double topY, double botY, double w, DiagramThemeColors theme)
    {
        var midY = (topY + botY) / 2.0;
        var sw = 1.45;
        string d;

        switch (delim)
        {
            case "(":
                d = string.Create(CultureInfo.InvariantCulture,
                    $"M {MathBox.Fmt(x + w)} {MathBox.Fmt(topY)} Q {MathBox.Fmt(x - 2.0)} {MathBox.Fmt(midY)} {MathBox.Fmt(x + w)} {MathBox.Fmt(botY)}");
                writer.DrawPath(d, null, theme.TextPrimary, sw);
                break;

            case ")":
                d = string.Create(CultureInfo.InvariantCulture,
                    $"M {MathBox.Fmt(x)} {MathBox.Fmt(topY)} Q {MathBox.Fmt(x + w + 2.0)} {MathBox.Fmt(midY)} {MathBox.Fmt(x)} {MathBox.Fmt(botY)}");
                writer.DrawPath(d, null, theme.TextPrimary, sw);
                break;

            case "[":
                d = string.Create(CultureInfo.InvariantCulture,
                    $"M {MathBox.Fmt(x + w)} {MathBox.Fmt(topY)} L {MathBox.Fmt(x + 1.5)} {MathBox.Fmt(topY)} L {MathBox.Fmt(x + 1.5)} {MathBox.Fmt(botY)} L {MathBox.Fmt(x + w)} {MathBox.Fmt(botY)}");
                writer.DrawPath(d, null, theme.TextPrimary, sw);
                break;

            case "]":
                d = string.Create(CultureInfo.InvariantCulture,
                    $"M {MathBox.Fmt(x)} {MathBox.Fmt(topY)} L {MathBox.Fmt(x + w - 1.5)} {MathBox.Fmt(topY)} L {MathBox.Fmt(x + w - 1.5)} {MathBox.Fmt(botY)} L {MathBox.Fmt(x)} {MathBox.Fmt(botY)}");
                writer.DrawPath(d, null, theme.TextPrimary, sw);
                break;

            case "{":
                d = string.Create(CultureInfo.InvariantCulture,
                    $"M {MathBox.Fmt(x + w)} {MathBox.Fmt(topY)} Q {MathBox.Fmt(x + (w * 0.4))} {MathBox.Fmt(topY)} {MathBox.Fmt(x + (w * 0.45))} {MathBox.Fmt(topY + 8.0)} L {MathBox.Fmt(x + (w * 0.45))} {MathBox.Fmt(midY - 6.0)} Q {MathBox.Fmt(x + (w * 0.45))} {MathBox.Fmt(midY)} {MathBox.Fmt(x)} {MathBox.Fmt(midY)} Q {MathBox.Fmt(x + (w * 0.45))} {MathBox.Fmt(midY)} {MathBox.Fmt(x + (w * 0.45))} {MathBox.Fmt(midY + 6.0)} L {MathBox.Fmt(x + (w * 0.45))} {MathBox.Fmt(botY - 8.0)} Q {MathBox.Fmt(x + (w * 0.4))} {MathBox.Fmt(botY)} {MathBox.Fmt(x + w)} {MathBox.Fmt(botY)}");
                writer.DrawPath(d, null, theme.TextPrimary, sw);
                break;

            case "}":
                d = string.Create(CultureInfo.InvariantCulture,
                    $"M {MathBox.Fmt(x)} {MathBox.Fmt(topY)} Q {MathBox.Fmt(x + (w * 0.6))} {MathBox.Fmt(topY)} {MathBox.Fmt(x + (w * 0.55))} {MathBox.Fmt(topY + 8.0)} L {MathBox.Fmt(x + (w * 0.55))} {MathBox.Fmt(midY - 6.0)} Q {MathBox.Fmt(x + (w * 0.55))} {MathBox.Fmt(midY)} {MathBox.Fmt(x + w)} {MathBox.Fmt(midY)} Q {MathBox.Fmt(x + (w * 0.55))} {MathBox.Fmt(midY)} {MathBox.Fmt(x + (w * 0.55))} {MathBox.Fmt(midY + 6.0)} L {MathBox.Fmt(x + (w * 0.55))} {MathBox.Fmt(botY - 8.0)} Q {MathBox.Fmt(x + (w * 0.6))} {MathBox.Fmt(botY)} {MathBox.Fmt(x)} {MathBox.Fmt(botY)}");
                writer.DrawPath(d, null, theme.TextPrimary, sw);
                break;

            case "|":
                writer.DrawLine(x + (w / 2.0), topY, x + (w / 2.0), botY, theme.TextPrimary, sw);
                break;
        }
    }
}
