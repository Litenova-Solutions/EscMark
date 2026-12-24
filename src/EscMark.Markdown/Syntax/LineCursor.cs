using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Syntax;

/// <summary>
/// Zero-allocation stack cursor encapsulating line bounds, pending plain-text tracking, and token emission.
/// </summary>
internal ref struct LineCursor
{
    public readonly ReadOnlySpan<char> Line;
    public int Position;
    public int PlainStart;

    public LineCursor(ReadOnlySpan<char> line)
    {
        Line = line;
        Position = 0;
        PlainStart = 0;
    }

    public readonly bool IsEnd => Position >= Line.Length;

    public readonly char Current => Line[Position];

    public readonly ReadOnlySpan<char> Remaining => Line[Position..];

    public readonly char? Peek(int offset)
    {
        int index = Position + offset;
        return (uint)index < (uint)Line.Length ? Line[index] : null;
    }

    public readonly bool StartsWith(ReadOnlySpan<char> value)
        => Remaining.StartsWith(value, StringComparison.Ordinal);

    public void Advance(int count = 1) => Position = Math.Min(Line.Length, Position + count);

    public void SyncPlainStart() => PlainStart = Position;

    public void FlushPlain(List<StyledSpan> spans)
    {
        if (Position > PlainStart)
        {
            spans.Add(new StyledSpan(Line[PlainStart..Position].ToString(), SyntaxPalette.Plain));
        }

        PlainStart = Position;
    }

    public void Emit(List<StyledSpan> spans, int start, int end, TextStyle style)
    {
        if (end > start)
        {
            spans.Add(new StyledSpan(Line[start..end].ToString(), style));
        }
    }

    public bool TryScanBlockCommentContinuation(List<StyledSpan> spans, bool inBlockComment)
    {
        if (!inBlockComment)
        {
            return false;
        }

        int endIdx = Remaining.IndexOf("*/");
        if (endIdx < 0)
        {
            Emit(spans, Position, Line.Length, SyntaxPalette.Comment);
            Position = Line.Length;
            PlainStart = Position;
            return true;
        }

        int endPos = Position + endIdx + 2;
        Emit(spans, Position, endPos, SyntaxPalette.Comment);
        Position = endPos;
        PlainStart = Position;
        return false;
    }

    public bool TryScanBlockCommentStart(List<StyledSpan> spans, out bool remainsOpen)
    {
        remainsOpen = false;
        if (Position + 1 >= Line.Length || Line[Position] != '/' || Line[Position + 1] != '*')
        {
            return false;
        }

        FlushPlain(spans);
        int endIdx = Line[(Position + 2)..].IndexOf("*/");
        if (endIdx < 0)
        {
            Emit(spans, Position, Line.Length, SyntaxPalette.Comment);
            Position = Line.Length;
            PlainStart = Position;
            remainsOpen = true;
            return true;
        }

        int endPos = Position + 2 + endIdx + 2;
        Emit(spans, Position, endPos, SyntaxPalette.Comment);
        Position = endPos;
        PlainStart = Position;
        return true;
    }

    public void ScanEscapedString(List<StyledSpan> spans, char quote)
    {
        FlushPlain(spans);
        int segStart = Position;
        Position++;

        while (!IsEnd)
        {
            if (Current == '\\' && Position + 1 < Line.Length)
            {
                Emit(spans, segStart, Position, SyntaxPalette.String);
                Emit(spans, Position, Position + 2, SyntaxPalette.Escape);
                Position += 2;
                segStart = Position;
                continue;
            }

            if (Current == quote)
            {
                Emit(spans, segStart, Position + 1, SyntaxPalette.String);
                Position++;
                PlainStart = Position;
                return;
            }

            Position++;
        }

        Emit(spans, segStart, Line.Length, SyntaxPalette.String);
        PlainStart = Position;
    }

    public int ScanQuotedEnd(int start, char quote)
    {
        int i = start + 1;
        while (i < Line.Length)
        {
            if (Line[i] == '\\' && i + 1 < Line.Length)
            {
                i += 2;
                continue;
            }

            if (Line[i] == quote)
            {
                return i + 1;
            }

            i++;
        }

        return Line.Length;
    }

    public int ScanNumberEnd(int start)
    {
        int i = start;
        while (i < Line.Length && (char.IsAsciiHexDigit(Line[i]) || Line[i] is '.' or '_' or 'x' or 'X' or 'b' or 'B' or 'f' or 'u' or 'l' or 'L' or 'm' or 'M'))
        {
            i++;
        }

        return i;
    }

    public int ScanIdentifierEnd()
    {
        int start = Position;
        Position++;
        while (!IsEnd && IsIdentifierPart(Current))
        {
            Position++;
        }

        return start;
    }

    public readonly bool IsFollowedByCall(int index)
    {
        int i = SkipSpaces(Line, index);
        if (i >= Line.Length)
        {
            return false;
        }

        if (Line[i] == '(')
        {
            return true;
        }

        if (Line[i] != '<')
        {
            return false;
        }

        int depth = 1;
        int j = i + 1;
        while (j < Line.Length && depth > 0 && j - i < 48)
        {
            char ch = Line[j];
            if (ch == '<')
            {
                depth++;
            }
            else if (ch == '>')
            {
                depth--;
            }
            else if (ch is ';' or '{' or '}' or '=')
            {
                return false;
            }

            j++;
        }

        if (depth != 0)
        {
            return false;
        }

        int afterGeneric = SkipSpaces(Line, j);
        return afterGeneric < Line.Length && Line[afterGeneric] == '(';
    }

    public static int SkipSpaces(ReadOnlySpan<char> line, int index)
    {
        int i = index;
        while (i < line.Length && line[i] == ' ')
        {
            i++;
        }

        return i;
    }

    public static bool IsIdentifierStart(char ch) => char.IsAsciiLetter(ch) || ch is '_' or '@';

    public static bool IsIdentifierPart(char ch) => char.IsAsciiLetterOrDigit(ch) || ch == '_';

    public static bool EndsWithWord(ReadOnlySpan<char> text, ReadOnlySpan<char> word)
        => text.EndsWith(word, StringComparison.Ordinal)
           && (text.Length == word.Length || !IsIdentifierPart(text[text.Length - word.Length - 1]));

    public static bool HasLowerCase(ReadOnlySpan<char> word)
    {
        foreach (char ch in word)
        {
            if (char.IsAsciiLetterLower(ch))
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsInterfaceName(ReadOnlySpan<char> word)
        => word.Length >= 3 && word[0] == 'I' && char.IsAsciiLetterUpper(word[1]) && char.IsAsciiLetterLower(word[2]);

    public static bool StartsWithUsingOrNamespace(ReadOnlySpan<char> trimmed)
        => trimmed.StartsWith("using ", StringComparison.Ordinal)
           || trimmed.StartsWith("global using ", StringComparison.Ordinal)
           || trimmed.StartsWith("namespace ", StringComparison.Ordinal);
}
