using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Abstractions.Syntax;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Syntax.Tokenizers;

/// <summary>
/// Tokenizes single JSON lines.
/// </summary>
internal sealed class JsonTokenizer : ILanguageTokenizer
{
    public HighlightedLine TokenizeLine(ReadOnlySpan<char> line, SyntaxLineState state)
    {
        List<StyledSpan> spans = [];
        LineCursor cursor = new(line);

        while (!cursor.IsEnd)
        {
            char ch = cursor.Current;
            if (ch == '"')
            {
                cursor.FlushPlain(spans);
                int endPos = cursor.ScanQuotedEnd(cursor.Position, '"');
                ReadOnlySpan<char> after = line[endPos..].TrimStart();
                TextStyle style = after.Length > 0 && after[0] == ':' ? SyntaxPalette.Property : SyntaxPalette.String;
                cursor.Emit(spans, cursor.Position, endPos, style);
                cursor.Position = endPos;
                cursor.SyncPlainStart();
                continue;
            }

            if (char.IsAsciiDigit(ch) || (ch == '-' && cursor.Peek(1) is { } next && char.IsAsciiDigit(next)))
            {
                cursor.FlushPlain(spans);
                int endPos = cursor.ScanNumberEnd(ch == '-' ? cursor.Position + 1 : cursor.Position);
                cursor.Emit(spans, cursor.Position, endPos, SyntaxPalette.Number);
                cursor.Position = endPos;
                cursor.SyncPlainStart();
                continue;
            }

            if (char.IsAsciiLetter(ch))
            {
                ScanJsonLiteral(ref cursor, spans);
                continue;
            }

            cursor.Advance();
        }

        cursor.FlushPlain(spans);
        return new HighlightedLine { Spans = spans, NextState = state };
    }

    private static void ScanJsonLiteral(ref LineCursor cursor, List<StyledSpan> spans)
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
            cursor.FlushPlain(spans);
            cursor.Emit(spans, start, saved, SyntaxPalette.Keyword);
            cursor.Position = saved;
            cursor.SyncPlainStart();
        }
    }
}
