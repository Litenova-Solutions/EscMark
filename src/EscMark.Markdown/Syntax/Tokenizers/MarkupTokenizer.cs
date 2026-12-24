using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Syntax;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Syntax.Tokenizers;

/// <summary>
/// Tokenizes single HTML or XML markup lines.
/// </summary>
internal sealed class MarkupTokenizer : ILanguageTokenizer
{
    public HighlightedLine TokenizeLine(ReadOnlySpan<char> line, SyntaxLineState state)
    {
        List<StyledSpan> spans = [];
        LineCursor cursor = new(line);

        while (!cursor.IsEnd)
        {
            if (cursor.StartsWith("<!--"))
            {
                cursor.FlushPlain(spans);
                int endIdx = line[(cursor.Position + 4)..].IndexOf("-->");
                int endPos = endIdx < 0 ? line.Length : cursor.Position + 4 + endIdx + 3;
                cursor.Emit(spans, cursor.Position, endPos, SyntaxPalette.Comment);
                cursor.Position = endPos;
                cursor.SyncPlainStart();
                continue;
            }

            if (cursor.Current == '<')
            {
                cursor.FlushPlain(spans);
                int tagEnd = cursor.Remaining.IndexOf('>');
                int endPos = tagEnd < 0 ? line.Length : cursor.Position + tagEnd + 1;
                HighlightTag(line[cursor.Position..endPos], spans);
                cursor.Position = endPos;
                cursor.SyncPlainStart();
                continue;
            }

            cursor.Advance();
        }

        cursor.FlushPlain(spans);
        return new HighlightedLine { Spans = spans, NextState = state };
    }

    private static void HighlightTag(ReadOnlySpan<char> tag, List<StyledSpan> spans)
    {
        LineCursor cursor = new(tag);
        while (!cursor.IsEnd)
        {
            char ch = cursor.Current;
            if (ch is '"' or '\'')
            {
                int end = cursor.ScanQuotedEnd(cursor.Position, ch);
                cursor.Emit(spans, cursor.Position, end, SyntaxPalette.String);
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

                cursor.Emit(spans, start, cursor.Position, SyntaxPalette.Plain);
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
                cursor.Emit(spans, start, cursor.Position, isTagName ? SyntaxPalette.Keyword : SyntaxPalette.Property);
                continue;
            }

            int wsStart = cursor.Position;
            while (!cursor.IsEnd && !LineCursor.IsIdentifierStart(cursor.Current) && cursor.Current is not ('<' or '>' or '/' or '=' or '"' or '\''))
            {
                cursor.Advance();
            }

            cursor.Emit(spans, wsStart, cursor.Position, SyntaxPalette.Plain);
        }
    }
}
