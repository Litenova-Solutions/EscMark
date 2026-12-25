using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Syntax.Tokenizers;

/// <summary>
/// Tokenizes single JSON lines directly into a <see cref="SpanSlabArena"/>.
/// </summary>
internal sealed class JsonTokenizer : ILanguageTokenizer
{
    public HighlightedLine TokenizeLine(ReadOnlyMemory<char> line, SyntaxLineState state, SpanSlabArena arena, int sourceOffsetBase = -1)
    {
        if (line.IsEmpty)
        {
            return new HighlightedLine { Spans = ReadOnlyMemory<StyledSpan>.Empty, NextState = state };
        }

        int mark = arena.Begin();
        LineCursor cursor = new(line, sourceOffsetBase);

        while (!cursor.IsEnd)
        {
            char ch = cursor.Current;
            if (ch == '"')
            {
                cursor.FlushPlain(arena, ref mark);
                int endPos = cursor.ScanQuotedEnd(cursor.Position, '"');
                ReadOnlySpan<char> after = cursor.Line[endPos..].TrimStart();
                TextStyle style = after.Length > 0 && after[0] == ':' ? SyntaxPalette.Property : SyntaxPalette.String;
                cursor.Emit(arena, ref mark, cursor.Position, endPos, style);
                cursor.Position = endPos;
                cursor.SyncPlainStart();
                continue;
            }

            if (char.IsAsciiDigit(ch) || (ch == '-' && cursor.Peek(1) is { } next && char.IsAsciiDigit(next)))
            {
                cursor.FlushPlain(arena, ref mark);
                int endPos = cursor.ScanNumberEnd(ch == '-' ? cursor.Position + 1 : cursor.Position);
                cursor.Emit(arena, ref mark, cursor.Position, endPos, SyntaxPalette.Number);
                cursor.Position = endPos;
                cursor.SyncPlainStart();
                continue;
            }

            if (char.IsAsciiLetter(ch))
            {
                ScanJsonLiteral(ref cursor, arena, ref mark);
                continue;
            }

            cursor.Advance();
        }

        cursor.FlushPlain(arena, ref mark);
        return new HighlightedLine { Spans = arena.Commit(mark), NextState = state };
    }

    private static void ScanJsonLiteral(ref LineCursor cursor, SpanSlabArena arena, ref int mark)
    {
        int start = cursor.Position;
        while (!cursor.IsEnd && char.IsAsciiLetter(cursor.Current))
        {
            cursor.Advance();
        }

        ReadOnlySpan<char> word = cursor.Line[start..cursor.Position];
        if (word is "true" or "false" or "null")
        {
            int saved = cursor.Position;
            cursor.Position = start;
            cursor.FlushPlain(arena, ref mark);
            cursor.Emit(arena, ref mark, start, saved, SyntaxPalette.Keyword);
            cursor.Position = saved;
            cursor.SyncPlainStart();
        }
    }
}
