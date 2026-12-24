using System.Runtime.CompilerServices;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Abstractions.Syntax;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Syntax.Tokenizers;

/// <summary>
/// Tokenizer for ECMAScript languages (JavaScript and TypeScript) configured by a <see cref="LanguageGrammar"/>.
/// </summary>
internal sealed class EcmaScriptTokenizer : ILanguageTokenizer
{
    private readonly LanguageGrammar _grammar;

    public EcmaScriptTokenizer(LanguageGrammar grammar)
    {
        ArgumentNullException.ThrowIfNull(grammar);
        _grammar = grammar;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public HighlightedLine TokenizeLine(ReadOnlySpan<char> line, SyntaxLineState state)
    {
        List<StyledSpan> spans = [];
        bool inBlockComment = TokenizeSegment(line, state.InBlockComment, spans);
        return new HighlightedLine
        {
            Spans = spans,
            NextState = state.WithBlockComment(inBlockComment),
        };
    }

    private bool TokenizeSegment(ReadOnlySpan<char> line, bool inBlockComment, List<StyledSpan> spans)
    {
        LineCursor cursor = new(line);
        while (!cursor.IsEnd)
        {
            if (inBlockComment)
            {
                inBlockComment = ScanJsDocContinuation(ref cursor, spans);
                continue;
            }

            if (cursor.StartsWith("//"))
            {
                cursor.FlushPlain(spans);
                cursor.Emit(spans, cursor.Position, line.Length, SyntaxPalette.Comment);
                return false;
            }

            if (cursor.StartsWith("/*"))
            {
                inBlockComment = ScanJsDocStart(ref cursor, spans);
                continue;
            }

            if (!TryScanToken(ref cursor, spans))
            {
                cursor.Advance();
            }
        }

        cursor.FlushPlain(spans);
        return inBlockComment;
    }

    private bool TryScanToken(ref LineCursor cursor, List<StyledSpan> spans)
    {
        char ch = cursor.Current;
        if (ch == '`')
        {
            cursor.FlushPlain(spans);
            cursor.Position = ScanTemplateLiteral(cursor.Line, cursor.Position, spans);
            cursor.SyncPlainStart();
            return true;
        }

        if (ch is '"' or '\'')
        {
            cursor.ScanEscapedString(spans, ch);
            return true;
        }

        if (ch == '@' && cursor.Peek(1) is { } next && char.IsAsciiLetter(next))
        {
            ScanDecorator(ref cursor, spans);
            return true;
        }

        if (char.IsAsciiDigit(ch) && (cursor.Position == 0 || !LineCursor.IsIdentifierPart(cursor.Line[cursor.Position - 1])))
        {
            cursor.FlushPlain(spans);
            int endPos = cursor.ScanNumberEnd(cursor.Position);
            cursor.Emit(spans, cursor.Position, endPos, SyntaxPalette.Number);
            cursor.Position = endPos;
            cursor.SyncPlainStart();
            return true;
        }

        if (LineCursor.IsIdentifierStart(ch))
        {
            ScanIdentifier(ref cursor, spans);
            return true;
        }

        return false;
    }

    private static void ScanDecorator(ref LineCursor cursor, List<StyledSpan> spans)
    {
        cursor.FlushPlain(spans);
        int start = cursor.Position;
        cursor.Advance();
        while (!cursor.IsEnd && LineCursor.IsIdentifierPart(cursor.Current))
        {
            cursor.Advance();
        }

        cursor.Emit(spans, start, cursor.Position, SyntaxPalette.Type);
        cursor.SyncPlainStart();
    }

    private void ScanIdentifier(ref LineCursor cursor, List<StyledSpan> spans)
    {
        int start = cursor.ScanIdentifierEnd();
        int end = cursor.Position;
        bool precededByDot = start > 0 && cursor.Line[start - 1] == '.';
        ReadOnlySpan<char> word = cursor.Line[start..end];

        if (ClassifyIdentifier(word, cursor, end, precededByDot) is { } style)
        {
            cursor.Position = start;
            cursor.FlushPlain(spans);
            cursor.Emit(spans, start, end, style);
            cursor.Position = end;
            cursor.SyncPlainStart();
        }
    }

    private TextStyle? ClassifyIdentifier(ReadOnlySpan<char> word, LineCursor cursor, int end, bool precededByDot)
    {
        if (!precededByDot && _grammar.KeywordLookup.Contains(word))
        {
            return SyntaxPalette.Keyword;
        }

        if (cursor.IsFollowedByCall(end))
        {
            return SyntaxPalette.Method;
        }

        if (!precededByDot && _grammar.IsTypeScript && _grammar.TypeLookup.Contains(word))
        {
            return SyntaxPalette.Interface;
        }

        if (precededByDot)
        {
            return SyntaxPalette.Property;
        }

        int afterWs = LineCursor.SkipSpaces(cursor.Line, end);
        if (afterWs < cursor.Line.Length
            && (cursor.Line[afterWs] == ':' || (cursor.Line[afterWs] == '?' && afterWs + 1 < cursor.Line.Length && cursor.Line[afterWs + 1] == ':')))
        {
            return SyntaxPalette.Property;
        }

        if (word.Length > 1 && char.IsAsciiLetterUpper(word[0]) && LineCursor.HasLowerCase(word))
        {
            return SyntaxPalette.Type;
        }

        return null;
    }

    private int ScanTemplateLiteral(ReadOnlySpan<char> line, int start, List<StyledSpan> spans)
    {
        int i = start + 1;
        int segStart = start;

        while (i < line.Length)
        {
            char ch = line[i];
            if (ch == '\\' && i + 1 < line.Length)
            {
                InterpolatedStringScanner.FlushStringSegment(line, segStart, i, spans);
                spans.Add(new StyledSpan(line[i..(i + 2)].ToString(), SyntaxPalette.Escape));
                i += 2;
                segStart = i;
                continue;
            }

            if (ch == '$' && i + 1 < line.Length && line[i + 1] == '{')
            {
                InterpolatedStringScanner.FlushStringSegment(line, segStart, i, spans);
                spans.Add(new StyledSpan("${", SyntaxPalette.Escape));
                int exprStart = i + 2;
                int closeBrace = InterpolatedStringScanner.FindMatchingBrace(line, exprStart);
                if (closeBrace > exprStart)
                {
                    TokenizeSegment(line[exprStart..closeBrace], inBlockComment: false, spans);
                }

                i = closeBrace;
                if (i < line.Length && line[i] == '}')
                {
                    spans.Add(new StyledSpan("}", SyntaxPalette.Escape));
                    i++;
                }

                segStart = i;
                continue;
            }

            if (ch == '`')
            {
                spans.Add(new StyledSpan(line[segStart..(i + 1)].ToString(), SyntaxPalette.String));
                return i + 1;
            }

            i++;
        }

        InterpolatedStringScanner.FlushStringSegment(line, segStart, line.Length, spans);
        return line.Length;
    }

    private static bool ScanJsDocContinuation(ref LineCursor cursor, List<StyledSpan> spans)
    {
        int endIdx = cursor.Remaining.IndexOf("*/");
        if (endIdx < 0)
        {
            HighlightJsDocComment(cursor.Remaining, spans);
            cursor.Position = cursor.Line.Length;
            cursor.SyncPlainStart();
            return true;
        }

        int endPos = cursor.Position + endIdx + 2;
        HighlightJsDocComment(cursor.Line[cursor.Position..endPos], spans);
        cursor.Position = endPos;
        cursor.SyncPlainStart();
        return false;
    }

    private static bool ScanJsDocStart(ref LineCursor cursor, List<StyledSpan> spans)
    {
        cursor.FlushPlain(spans);
        int endIdx = cursor.Line[(cursor.Position + 2)..].IndexOf("*/");
        if (endIdx < 0)
        {
            HighlightJsDocComment(cursor.Remaining, spans);
            cursor.Position = cursor.Line.Length;
            cursor.SyncPlainStart();
            return true;
        }

        int endPos = cursor.Position + 2 + endIdx + 2;
        HighlightJsDocComment(cursor.Line[cursor.Position..endPos], spans);
        cursor.Position = endPos;
        cursor.SyncPlainStart();
        return false;
    }

    private static void HighlightJsDocComment(ReadOnlySpan<char> text, List<StyledSpan> spans)
    {
        int i = 0;
        int segStart = 0;
        while (i < text.Length)
        {
            if (text[i] == '@' && i + 1 < text.Length && char.IsAsciiLetter(text[i + 1]))
            {
                if (i > segStart)
                {
                    spans.Add(new StyledSpan(text[segStart..i].ToString(), SyntaxPalette.Comment));
                }

                int start = i++;
                while (i < text.Length && char.IsAsciiLetter(text[i]))
                {
                    i++;
                }

                spans.Add(new StyledSpan(text[start..i].ToString(), SyntaxPalette.DocTag));
                segStart = i;
                continue;
            }

            i++;
        }

        if (segStart < text.Length)
        {
            spans.Add(new StyledSpan(text[segStart..].ToString(), SyntaxPalette.Comment));
        }
    }
}
