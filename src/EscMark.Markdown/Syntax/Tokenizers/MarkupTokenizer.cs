using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Syntax.Tokenizers;

/// <summary>
/// Tokenizes single HTML or XML markup lines directly into a <see cref="SpanSlabArena"/>.
/// </summary>
internal sealed class MarkupTokenizer : ILanguageTokenizer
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
            int nextLt = cursor.Remaining.IndexOf('<');
            if (nextLt < 0)
            {
                cursor.Position = cursor.Line.Length;
                break;
            }

            cursor.Position += nextLt;
            if (cursor.StartsWith("<!--"))
            {
                cursor.FlushPlain(arena, ref mark);
                int endIdx = cursor.Line[(cursor.Position + 4)..].IndexOf("-->", StringComparison.Ordinal);
                int endPos = endIdx < 0 ? cursor.Line.Length : cursor.Position + 4 + endIdx + 3;
                cursor.Emit(arena, ref mark, cursor.Position, endPos, SyntaxPalette.Comment);
                cursor.Position = endPos;
                cursor.SyncPlainStart();
                continue;
            }

            cursor.FlushPlain(arena, ref mark);
            int tagEnd = cursor.Remaining.IndexOf('>');
            int tagEndPos = tagEnd < 0 ? cursor.Line.Length : cursor.Position + tagEnd + 1;
            int tagOffsetBase = sourceOffsetBase >= 0 ? sourceOffsetBase + cursor.Position : -1;
            HighlightTag(line.Slice(cursor.Position, tagEndPos - cursor.Position), tagOffsetBase, arena, ref mark);
            cursor.Position = tagEndPos;
            cursor.SyncPlainStart();
        }

        cursor.FlushPlain(arena, ref mark);
        return new HighlightedLine { Spans = arena.Commit(mark), NextState = state };
    }

    private static void HighlightTag(ReadOnlyMemory<char> tagMem, int sourceOffsetBase, SpanSlabArena arena, ref int mark)
    {
        LineCursor cursor = new(tagMem, sourceOffsetBase);
        ReadOnlySpan<char> tag = cursor.Line;
        while (!cursor.IsEnd)
        {
            char ch = cursor.Current;
            if (ch is '"' or '\'')
            {
                int end = cursor.ScanQuotedEnd(cursor.Position, ch);
                cursor.Emit(arena, ref mark, cursor.Position, end, SyntaxPalette.String);
                cursor.Position = end;
                continue;
            }

            if (ch is '<' or '>' or '/' or '=')
            {
                int start = cursor.Position;
                cursor.Advance();
                if (start == 0 && !cursor.IsEnd && cursor.Current == '/')
                {
                    cursor.Advance();
                }

                cursor.Emit(arena, ref mark, start, cursor.Position, SyntaxPalette.Plain);
                continue;
            }

            if (LineCursor.IsIdentifierStart(ch))
            {
                int start = cursor.Position;
                while (!cursor.IsEnd && (LineCursor.IsIdentifierPart(cursor.Current) || cursor.Current is '-' or ':'))
                {
                    cursor.Advance();
                }

                bool isTagName = start <= 2 && tag[0] == '<';
                cursor.Emit(arena, ref mark, start, cursor.Position, isTagName ? SyntaxPalette.Keyword : SyntaxPalette.Property);
                continue;
            }

            int wsStart = cursor.Position;
            while (!cursor.IsEnd && !LineCursor.IsIdentifierStart(cursor.Current) && cursor.Current is not ('<' or '>' or '/' or '=' or '"' or '\''))
            {
                cursor.Advance();
            }

            cursor.Emit(arena, ref mark, wsStart, cursor.Position, SyntaxPalette.Plain);
        }
    }
}
