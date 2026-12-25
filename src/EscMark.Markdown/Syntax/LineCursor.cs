using System.Buffers;
using System.Runtime.CompilerServices;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Syntax;

/// <summary>
/// Zero-allocation stack cursor encapsulating line bounds, pending plain-text tracking, and direct arena token emission.
/// </summary>
internal ref struct LineCursor
{
    private static readonly SearchValues<char> NumberChars =
        SearchValues.Create("0123456789abcdefABCDEF._xXbBfFuUlLmM");

    private static readonly SearchValues<char> IdentifierPartChars =
        SearchValues.Create("0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz_");

    public readonly ReadOnlyMemory<char> Source;
    public readonly ReadOnlySpan<char> Line;
    public readonly int SourceOffsetBase;
    public int Position;
    public int PlainStart;

    public LineCursor(ReadOnlyMemory<char> source, int sourceOffsetBase = -1)
    {
        Source = source;
        Line = source.Span;
        SourceOffsetBase = sourceOffsetBase;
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

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool StartsWith(ReadOnlySpan<char> value)
        => Remaining.StartsWith(value, StringComparison.Ordinal);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Advance(int count = 1) => Position = Math.Min(Line.Length, Position + count);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void SyncPlainStart() => PlainStart = Position;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void FlushPlain(SpanSlabArena arena, ref int mark)
    {
        if (Position > PlainStart)
        {
            Emit(arena, ref mark, PlainStart, Position, SyntaxPalette.Plain);
        }

        PlainStart = Position;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly void Emit(SpanSlabArena arena, ref int mark, int start, int end, TextStyle style)
    {
        int len = end - start;
        if (len > 0)
        {
            SourceRange? range = SourceOffsetBase >= 0 ? new SourceRange(SourceOffsetBase + start, len) : null;
            arena.Add(new StyledSpan(Source.Slice(start, len), style, null, range), ref mark);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly void EmitLiteral(SpanSlabArena arena, ref int mark, string literal, int start, int len, TextStyle style)
    {
        SourceRange? range = SourceOffsetBase >= 0 ? new SourceRange(SourceOffsetBase + start, len) : null;
        arena.Add(new StyledSpan(literal, style, null, range), ref mark);
    }

    public bool TryScanBlockCommentContinuation(SpanSlabArena arena, ref int mark, bool inBlockComment)
    {
        if (!inBlockComment)
        {
            return false;
        }

        int endIdx = Remaining.IndexOf("*/", StringComparison.Ordinal);
        if (endIdx < 0)
        {
            Emit(arena, ref mark, Position, Line.Length, SyntaxPalette.Comment);
            Position = Line.Length;
            PlainStart = Position;
            return true;
        }

        int endPos = Position + endIdx + 2;
        Emit(arena, ref mark, Position, endPos, SyntaxPalette.Comment);
        Position = endPos;
        PlainStart = Position;
        return false;
    }

    public bool TryScanBlockCommentStart(SpanSlabArena arena, ref int mark, out bool remainsOpen)
    {
        remainsOpen = false;
        if (Position + 1 >= Line.Length || Line[Position] != '/' || Line[Position + 1] != '*')
        {
            return false;
        }

        FlushPlain(arena, ref mark);
        int endIdx = Line[(Position + 2)..].IndexOf("*/", StringComparison.Ordinal);
        if (endIdx < 0)
        {
            Emit(arena, ref mark, Position, Line.Length, SyntaxPalette.Comment);
            Position = Line.Length;
            PlainStart = Position;
            remainsOpen = true;
            return true;
        }

        int endPos = Position + 2 + endIdx + 2;
        Emit(arena, ref mark, Position, endPos, SyntaxPalette.Comment);
        Position = endPos;
        PlainStart = Position;
        return true;
    }

    public void ScanEscapedString(SpanSlabArena arena, ref int mark, char quote)
    {
        FlushPlain(arena, ref mark);
        int segStart = Position;
        Position++;

        while (!IsEnd)
        {
            int nextSpecial = Line[Position..].IndexOfAny(quote, '\\');
            if (nextSpecial < 0)
            {
                Emit(arena, ref mark, segStart, Line.Length, SyntaxPalette.String);
                Position = Line.Length;
                PlainStart = Position;
                return;
            }

            Position += nextSpecial;
            if (Line[Position] == '\\' && Position + 1 < Line.Length)
            {
                Emit(arena, ref mark, segStart, Position, SyntaxPalette.String);
                Emit(arena, ref mark, Position, Position + 2, SyntaxPalette.Escape);
                Position += 2;
                segStart = Position;
                continue;
            }

            if (Line[Position] == quote)
            {
                Emit(arena, ref mark, segStart, Position + 1, SyntaxPalette.String);
                Position++;
                PlainStart = Position;
                return;
            }

            Position++;
        }

        Emit(arena, ref mark, segStart, Line.Length, SyntaxPalette.String);
        PlainStart = Position;
    }

    public readonly int ScanQuotedEnd(int start, char quote)
    {
        int i = start + 1;
        while (i < Line.Length)
        {
            int next = Line[i..].IndexOfAny(quote, '\\');
            if (next < 0)
            {
                return Line.Length;
            }

            i += next;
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

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly int ScanNumberEnd(int start)
    {
        int rel = Line[start..].IndexOfAnyExcept(NumberChars);
        return rel < 0 ? Line.Length : start + rel;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int ScanIdentifierEnd()
    {
        int start = Position;
        int rel = Line[(start + 1)..].IndexOfAnyExcept(IdentifierPartChars);
        Position = rel < 0 ? Line.Length : start + 1 + rel;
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

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int SkipSpaces(ReadOnlySpan<char> line, int index)
    {
        int i = index;
        while (i < line.Length && line[i] == ' ')
        {
            i++;
        }

        return i;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsIdentifierStart(char ch) => char.IsAsciiLetter(ch) || ch is '_' or '@';

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsIdentifierPart(char ch) => char.IsAsciiLetterOrDigit(ch) || ch == '_';

    public static bool EndsWithWord(ReadOnlySpan<char> text, ReadOnlySpan<char> word)
        => text.EndsWith(word, StringComparison.Ordinal)
           && (text.Length == word.Length || !IsIdentifierPart(text[text.Length - word.Length - 1]));

    public static bool HasLowerCase(ReadOnlySpan<char> word)
    {
        for (int i = 0; i < word.Length; i++)
        {
            if (char.IsAsciiLetterLower(word[i]))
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
