using System.Text;
using EscMark.Diagrams.Svg;

namespace EscMark.Diagrams.Math;

internal sealed class MathParser
{
    private readonly MathSymbolTable _symbols = new();
    private readonly MathBoxBuilder _builder = new();
    private readonly SvgTextMeasurer _measurer = new();

    public MathBox Parse(string source, double fontSize = 22.0)
    {
        var input = source.Trim();
        var pos = 0;
        return ParseSequence(input, ref pos, fontSize, stopOnCloseBrace: false, stopOnRight: false, stopOnMatrixSep: false);
    }

    private MathBox ParseSequence(
        string input,
        ref int pos,
        double fontSize,
        bool stopOnCloseBrace,
        bool stopOnRight,
        bool stopOnMatrixSep)
    {
        var items = new List<MathBox>();

        while (pos < input.Length)
        {
            SkipWhitespace(input, ref pos);
            if (pos >= input.Length)
            {
                break;
            }

            var ch = input[pos];
            if (stopOnCloseBrace && ch == '}')
            {
                break;
            }

            if (stopOnMatrixSep && ch == '&')
            {
                break;
            }

            if (stopOnMatrixSep && ch == '\\' && pos + 1 < input.Length && input[pos + 1] == '\\')
            {
                break;
            }

            if (stopOnRight && MatchKeyword(input, pos, "\\right"))
            {
                break;
            }

            if (stopOnMatrixSep && MatchKeyword(input, pos, "\\end"))
            {
                break;
            }

            var atom = ParseAtom(input, ref pos, fontSize);
            if (atom is null)
            {
                continue;
            }

            MathBox? sub = null;
            MathBox? sup = null;
            while (pos < input.Length)
            {
                SkipWhitespace(input, ref pos);
                if (pos >= input.Length)
                {
                    break;
                }

                if (input[pos] == '_')
                {
                    pos++;
                    sub = ParseScriptArgument(input, ref pos, fontSize * 0.72);
                }
                else if (input[pos] == '^')
                {
                    pos++;
                    sup = ParseScriptArgument(input, ref pos, fontSize * 0.72);
                }
                else
                {
                    break;
                }
            }

            if (sub is not null || sup is not null)
            {
                atom = _builder.BuildScripts(atom, sub, sup, fontSize);
            }

            items.Add(atom);
        }

        return MathBox.Horizontal(items, gap: fontSize * 0.04);
    }

    private MathBox? ParseAtom(string input, ref int pos, double fontSize)
    {
        SkipWhitespace(input, ref pos);
        if (pos >= input.Length)
        {
            return null;
        }

        var ch = input[pos];
        if (ch == '{')
        {
            pos++;
            var group = ParseSequence(input, ref pos, fontSize, stopOnCloseBrace: true, stopOnRight: false, stopOnMatrixSep: false);
            if (pos < input.Length && input[pos] == '}')
            {
                pos++;
            }

            return group;
        }

        if (ch == '\\')
        {
            return ParseCommand(input, ref pos, fontSize);
        }

        pos++;
        if (ch == ' ')
        {
            return MathBox.Empty(width: fontSize * 0.25);
        }

        var isItalic = char.IsAsciiLetter(ch);
        var isOp = ch is '+' or '-' or '=' or '<' or '>' or ',';
        var glyphStr = ch == '-' ? "\u2212" : ch.ToString();
        var w = _measurer.MeasureWidth(glyphStr, fontSize) + (isOp ? fontSize * 0.28 : fontSize * 0.03);
        var box = MathBox.Glyph(glyphStr, fontSize, _measurer.MeasureWidth(glyphStr, fontSize) + (isOp ? fontSize * 0.14 : 0), isItalic: isItalic);
        if (isOp)
        {
            return MathBox.Horizontal([MathBox.Empty(fontSize * 0.14), box, MathBox.Empty(fontSize * 0.14)]);
        }

        return box;
    }

    private MathBox? ParseCommand(string input, ref int pos, double fontSize)
    {
        pos++; // skip '\'
        if (pos >= input.Length)
        {
            return null;
        }

        // Single-character command (e.g. \{, \}, \, \;, \ , \\)
        if (!char.IsAsciiLetter(input[pos]))
        {
            var sym = input[pos++];
            return sym switch
            {
                ',' => MathBox.Empty(fontSize * 0.16),
                ';' => MathBox.Empty(fontSize * 0.28),
                ':' => MathBox.Empty(fontSize * 0.22),
                ' ' => MathBox.Empty(fontSize * 0.28),
                '!' => MathBox.Empty(0),
                _ => MathBox.Glyph(sym.ToString(), fontSize, _measurer.MeasureWidth(sym.ToString(), fontSize))
            };
        }

        var start = pos;
        while (pos < input.Length && char.IsAsciiLetter(input[pos]))
        {
            pos++;
        }

        var cmd = input[start..pos];
        switch (cmd)
        {
            case "frac" or "dfrac" or "tfrac":
            {
                var num = ParseScriptArgument(input, ref pos, fontSize * 0.86);
                var den = ParseScriptArgument(input, ref pos, fontSize * 0.86);
                return _builder.BuildFraction(num, den, fontSize);
            }

            case "sqrt":
            {
                MathBox? indexBox = null;
                SkipWhitespace(input, ref pos);
                if (pos < input.Length && input[pos] == '[')
                {
                    pos++;
                    var closeIdx = input.IndexOf(']', pos);
                    if (closeIdx > pos)
                    {
                        var idxStr = input[pos..closeIdx];
                        pos = closeIdx + 1;
                        indexBox = Parse(idxStr, fontSize * 0.56);
                    }
                }

                var radicand = ParseScriptArgument(input, ref pos, fontSize);
                return _builder.BuildRadical(radicand, indexBox, fontSize);
            }

            case "left":
            {
                var leftDelim = ReadDelimiter(input, ref pos);
                var inner = ParseSequence(input, ref pos, fontSize, stopOnCloseBrace: false, stopOnRight: true, stopOnMatrixSep: false);
                var rightDelim = string.Empty;
                if (MatchKeyword(input, pos, "\\right"))
                {
                    pos += "\\right".Length;
                    rightDelim = ReadDelimiter(input, ref pos);
                }

                return _builder.BuildDelimited(inner, leftDelim, rightDelim, fontSize);
            }

            case "begin":
            {
                var envName = ReadBraceText(input, ref pos).Trim();
                return ParseEnvironment(input, ref pos, envName, fontSize);
            }

            case "text" or "mathrm" or "operatorname":
            {
                var raw = ReadBraceText(input, ref pos);
                var w = _measurer.MeasureWidth(raw, fontSize * 0.92);
                return MathBox.Glyph(raw, fontSize * 0.92, w, isItalic: false);
            }

            case "mathbf" or "boldsymbol":
            {
                var raw = ReadBraceText(input, ref pos);
                var w = _measurer.MeasureWidth(raw, fontSize, isBold: true);
                return MathBox.Glyph(raw, fontSize, w, isBold: true);
            }

            case "mathbb":
            {
                var raw = ReadBraceText(input, ref pos);
                var mapped = _symbols.ToBlackboard(raw);
                var w = _measurer.MeasureWidth(mapped, fontSize);
                return MathBox.Glyph(mapped, fontSize, w, isBold: false, useAccentColor: true);
            }

            case "hat" or "bar" or "vec" or "overline" or "underline":
            {
                var inner = ParseScriptArgument(input, ref pos, fontSize);
                return _builder.BuildAccent(inner, cmd, fontSize);
            }

            case "quad":
                return MathBox.Empty(fontSize * 0.9);

            case "qquad":
                return MathBox.Empty(fontSize * 1.8);

            case "displaystyle" or "textstyle" or "scriptstyle" or "limits" or "nolimits":
                return MathBox.Empty(0);
        }

        if (_symbols.TryLookup(cmd, out var symbol, out var isBigOp, out var isSpacing))
        {
            var effectiveSize = isBigOp && symbol.Length == 1 ? fontSize * 1.38 : fontSize;
            var w = _measurer.MeasureWidth(symbol, effectiveSize);
            var box = MathBox.Glyph(symbol, effectiveSize, w, isItalic: false, isBigOperator: isBigOp);
            if (isSpacing)
            {
                return MathBox.Horizontal([MathBox.Empty(fontSize * 0.16), box, MathBox.Empty(fontSize * 0.16)]);
            }

            return box;
        }

        var fallbackW = _measurer.MeasureWidth(cmd, fontSize * 0.9);
        return MathBox.Glyph(cmd, fontSize * 0.9, fallbackW);
    }

    private MathBox ParseEnvironment(string input, ref int pos, string envName, double fontSize)
    {
        var rows = new List<IReadOnlyList<MathBox>>();
        var currentRow = new List<MathBox>();

        while (pos < input.Length)
        {
            SkipWhitespace(input, ref pos);
            if (MatchKeyword(input, pos, "\\end"))
            {
                pos += "\\end".Length;
                _ = ReadBraceText(input, ref pos);
                break;
            }

            var cell = ParseSequence(input, ref pos, fontSize * 0.92, stopOnCloseBrace: false, stopOnRight: false, stopOnMatrixSep: true);
            currentRow.Add(cell);

            SkipWhitespace(input, ref pos);
            if (pos < input.Length && input[pos] == '&')
            {
                pos++;
            }
            else if (pos + 1 < input.Length && input[pos] == '\\' && input[pos + 1] == '\\')
            {
                pos += 2;
                rows.Add(currentRow);
                currentRow = [];
            }
        }

        if (currentRow.Count > 0)
        {
            rows.Add(currentRow);
        }

        return _builder.BuildMatrix(rows, envName, fontSize);
    }

    private MathBox ParseScriptArgument(string input, ref int pos, double fontSize)
    {
        SkipWhitespace(input, ref pos);
        if (pos >= input.Length)
        {
            return MathBox.Empty();
        }

        if (input[pos] == '{')
        {
            pos++;
            var group = ParseSequence(input, ref pos, fontSize, stopOnCloseBrace: true, stopOnRight: false, stopOnMatrixSep: false);
            if (pos < input.Length && input[pos] == '}')
            {
                pos++;
            }

            return group;
        }

        return ParseAtom(input, ref pos, fontSize) ?? MathBox.Empty();
    }

    private static string ReadBraceText(string input, ref int pos)
    {
        SkipWhitespace(input, ref pos);
        if (pos >= input.Length)
        {
            return string.Empty;
        }

        if (input[pos] != '{')
        {
            return input[pos++].ToString();
        }

        pos++;
        var depth = 1;
        var sb = new StringBuilder();
        while (pos < input.Length && depth > 0)
        {
            var ch = input[pos++];
            if (ch == '{')
            {
                depth++;
                sb.Append(ch);
            }
            else if (ch == '}')
            {
                depth--;
                if (depth > 0)
                {
                    sb.Append(ch);
                }
            }
            else
            {
                sb.Append(ch);
            }
        }

        return sb.ToString();
    }

    private static string ReadDelimiter(string input, ref int pos)
    {
        SkipWhitespace(input, ref pos);
        if (pos >= input.Length)
        {
            return string.Empty;
        }

        if (input[pos] == '\\')
        {
            pos++;
            if (pos >= input.Length)
            {
                return string.Empty;
            }

            if (input[pos] is '{' or '}')
            {
                return input[pos++].ToString();
            }

            var start = pos;
            while (pos < input.Length && char.IsAsciiLetter(input[pos]))
            {
                pos++;
            }

            return input[start..pos] switch
            {
                "lbrace" => "{",
                "rbrace" => "}",
                "lvert" or "rvert" => "|",
                _ => "|"
            };
        }

        return input[pos++].ToString();
    }

    private static bool MatchKeyword(string input, int pos, string keyword)
    {
        return pos + keyword.Length <= input.Length &&
               string.Compare(input, pos, keyword, 0, keyword.Length, StringComparison.Ordinal) == 0 &&
               (pos + keyword.Length == input.Length || !char.IsAsciiLetter(input[pos + keyword.Length]));
    }

    private static void SkipWhitespace(string input, ref int pos)
    {
        while (pos < input.Length && char.IsWhiteSpace(input[pos]))
        {
            pos++;
        }
    }
}
