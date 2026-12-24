using System.Runtime.CompilerServices;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Abstractions.Syntax;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Syntax.Tokenizers;

/// <summary>
/// Tokenizer for C# source lines, including preprocessor directives, interpolated/verbatim strings, and XML doc comments.
/// </summary>
internal sealed class CSharpTokenizer : ILanguageTokenizer
{
    private readonly LanguageGrammar _grammar = LanguageGrammarCatalog.CSharp;

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public HighlightedLine TokenizeLine(ReadOnlySpan<char> line, SyntaxLineState state)
    {
        List<StyledSpan> spans = [];
        if (!state.InBlockComment && line.TrimStart().StartsWith('#'))
        {
            spans.Add(new StyledSpan(line.ToString(), SyntaxPalette.Preprocessor));
            return new HighlightedLine { Spans = spans, NextState = state };
        }

        bool isUsingOrNamespace = !state.InBlockComment && LineCursor.StartsWithUsingOrNamespace(line.TrimStart());
        bool inBlockComment = TokenizeSegment(line, isUsingOrNamespace, state.InBlockComment, spans);
        return new HighlightedLine
        {
            Spans = spans,
            NextState = state.WithBlockComment(inBlockComment),
        };
    }

    private bool TokenizeSegment(
        ReadOnlySpan<char> line,
        bool isUsingOrNamespace,
        bool inBlockComment,
        List<StyledSpan> spans)
    {
        LineCursor cursor = new(line);
        while (!cursor.IsEnd)
        {
            if (inBlockComment)
            {
                inBlockComment = cursor.TryScanBlockCommentContinuation(spans, inBlockComment);
                continue;
            }

            if (cursor.StartsWith("///"))
            {
                cursor.FlushPlain(spans);
                HighlightXmlDocComment(cursor.Remaining, spans);
                return false;
            }

            if (cursor.StartsWith("//"))
            {
                cursor.FlushPlain(spans);
                cursor.Emit(spans, cursor.Position, line.Length, SyntaxPalette.Comment);
                return false;
            }

            if (cursor.TryScanBlockCommentStart(spans, out bool remainsOpen))
            {
                inBlockComment = remainsOpen;
                continue;
            }

            if (!TryScanToken(ref cursor, isUsingOrNamespace, spans))
            {
                cursor.Advance();
            }
        }

        cursor.FlushPlain(spans);
        return inBlockComment;
    }

    private bool TryScanToken(ref LineCursor cursor, bool isUsingOrNamespace, List<StyledSpan> spans)
    {
        if (TryStartString(cursor.Line, cursor.Position, out bool isInterpolated, out bool isVerbatim, out int quoteStart))
        {
            cursor.FlushPlain(spans);
            cursor.Position = ScanString(cursor.Line, cursor.Position, quoteStart, isInterpolated, isVerbatim, spans);
            cursor.SyncPlainStart();
            return true;
        }

        char ch = cursor.Current;
        if (ch == '\'')
        {
            cursor.FlushPlain(spans);
            int endPos = cursor.ScanQuotedEnd(cursor.Position, '\'');
            cursor.Emit(spans, cursor.Position, endPos, SyntaxPalette.String);
            cursor.Position = endPos;
            cursor.SyncPlainStart();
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
            ScanIdentifier(ref cursor, isUsingOrNamespace, spans);
            return true;
        }

        return false;
    }

    private void ScanIdentifier(ref LineCursor cursor, bool isUsingOrNamespace, List<StyledSpan> spans)
    {
        int start = cursor.ScanIdentifierEnd();
        int end = cursor.Position;
        bool precededByDot = start > 0 && cursor.Line[start - 1] == '.';
        ReadOnlySpan<char> word = cursor.Line[start..end];

        if (ClassifyIdentifier(word, cursor, start, end, precededByDot, isUsingOrNamespace) is { } style)
        {
            cursor.Position = start;
            cursor.FlushPlain(spans);
            cursor.Emit(spans, start, end, style);
            cursor.Position = end;
            cursor.SyncPlainStart();
        }
    }

    private TextStyle? ClassifyIdentifier(
        ReadOnlySpan<char> word,
        LineCursor cursor,
        int start,
        int end,
        bool precededByDot,
        bool isUsingOrNamespace)
    {
        if (word.Length > 1 && word[0] == '@')
        {
            return null;
        }

        if (!precededByDot && _grammar.KeywordLookup.Contains(word))
        {
            return SyntaxPalette.Keyword;
        }

        if (isUsingOrNamespace)
        {
            return null;
        }

        if (start > 0 && cursor.Line[start - 1] == '[')
        {
            return SyntaxPalette.Type;
        }

        if (cursor.IsFollowedByCall(end))
        {
            ReadOnlySpan<char> before = cursor.Line[..start].TrimEnd();
            if (LineCursor.EndsWithWord(before, "class")
                || LineCursor.EndsWithWord(before, "record")
                || LineCursor.EndsWithWord(before, "struct")
                || LineCursor.EndsWithWord(before, "new"))
            {
                return SyntaxPalette.Type;
            }

            return SyntaxPalette.Method;
        }

        if (LineCursor.IsInterfaceName(word) || (word.Length >= 2 && word[0] == 'T' && char.IsAsciiLetterUpper(word[1])))
        {
            return SyntaxPalette.Interface;
        }

        if ((word.Length > 1 && word[0] == '_' && char.IsAsciiLetter(word[1])) || precededByDot)
        {
            return SyntaxPalette.Property;
        }

        if (_grammar.TypeLookup.Contains(word)
            || (word.Length > 1 && char.IsAsciiLetterUpper(word[0]) && LineCursor.HasLowerCase(word)))
        {
            return SyntaxPalette.Type;
        }

        return null;
    }

    private static bool TryStartString(
        ReadOnlySpan<char> line,
        int index,
        out bool isInterpolated,
        out bool isVerbatim,
        out int quoteStart)
    {
        isInterpolated = false;
        isVerbatim = false;
        quoteStart = index;

        char ch = line[index];
        if (ch == '"')
        {
            return true;
        }

        if (ch == '$' && index + 1 < line.Length)
        {
            if (line[index + 1] == '"')
            {
                isInterpolated = true;
                quoteStart = index + 1;
                return true;
            }

            if (line[index + 1] == '@' && index + 2 < line.Length && line[index + 2] == '"')
            {
                isInterpolated = true;
                isVerbatim = true;
                quoteStart = index + 2;
                return true;
            }
        }

        if (ch == '@' && index + 1 < line.Length)
        {
            if (line[index + 1] == '"')
            {
                isVerbatim = true;
                quoteStart = index + 1;
                return true;
            }

            if (line[index + 1] == '$' && index + 2 < line.Length && line[index + 2] == '"')
            {
                isInterpolated = true;
                isVerbatim = true;
                quoteStart = index + 2;
                return true;
            }
        }

        return false;
    }

    private int ScanString(
        ReadOnlySpan<char> line,
        int tokenStart,
        int quoteStart,
        bool isInterpolated,
        bool isVerbatim,
        List<StyledSpan> spans)
    {
        int i = quoteStart + 1;
        int segStart = tokenStart;

        while (i < line.Length)
        {
            char ch = line[i];
            if (!isVerbatim && ch == '\\' && i + 1 < line.Length)
            {
                InterpolatedStringScanner.FlushStringSegment(line, segStart, i, spans);
                spans.Add(new StyledSpan(line[i..(i + 2)].ToString(), SyntaxPalette.Escape));
                i += 2;
                segStart = i;
                continue;
            }

            if (isVerbatim && ch == '"' && i + 1 < line.Length && line[i + 1] == '"')
            {
                InterpolatedStringScanner.FlushStringSegment(line, segStart, i, spans);
                spans.Add(new StyledSpan("\"\"", SyntaxPalette.Escape));
                i += 2;
                segStart = i;
                continue;
            }

            if (isInterpolated && ch == '{')
            {
                i = HandleInterpolation(line, i, ref segStart, spans);
                continue;
            }

            if (isInterpolated && ch == '}' && i + 1 < line.Length && line[i + 1] == '}')
            {
                InterpolatedStringScanner.FlushStringSegment(line, segStart, i, spans);
                spans.Add(new StyledSpan("}}", SyntaxPalette.Escape));
                i += 2;
                segStart = i;
                continue;
            }

            if (ch == '"')
            {
                spans.Add(new StyledSpan(line[segStart..(i + 1)].ToString(), SyntaxPalette.String));
                return i + 1;
            }

            i++;
        }

        InterpolatedStringScanner.FlushStringSegment(line, segStart, line.Length, spans);
        return line.Length;
    }

    private int HandleInterpolation(ReadOnlySpan<char> line, int index, ref int segStart, List<StyledSpan> spans)
    {
        InterpolatedStringScanner.FlushStringSegment(line, segStart, index, spans);
        if (index + 1 < line.Length && line[index + 1] == '{')
        {
            spans.Add(new StyledSpan("{{", SyntaxPalette.Escape));
            segStart = index + 2;
            return segStart;
        }

        spans.Add(new StyledSpan("{", SyntaxPalette.Escape));
        int exprStart = index + 1;
        int closeBrace = InterpolatedStringScanner.FindMatchingBrace(line, exprStart);
        ReadOnlySpan<char> expr = line[exprStart..closeBrace];
        int formatColon = expr.IndexOf(':');
        if (formatColon > 0)
        {
            TokenizeSegment(expr[..formatColon], isUsingOrNamespace: false, inBlockComment: false, spans);
            spans.Add(new StyledSpan(expr[formatColon..].ToString(), SyntaxPalette.Number));
        }
        else if (!expr.IsEmpty)
        {
            TokenizeSegment(expr, isUsingOrNamespace: false, inBlockComment: false, spans);
        }

        int i = closeBrace;
        if (i < line.Length && line[i] == '}')
        {
            spans.Add(new StyledSpan("}", SyntaxPalette.Escape));
            i++;
        }

        segStart = i;
        return i;
    }

    private static void HighlightXmlDocComment(ReadOnlySpan<char> text, List<StyledSpan> spans)
    {
        int i = 0;
        int segStart = 0;
        while (i < text.Length)
        {
            if (text[i] == '<')
            {
                int close = text[i..].IndexOf('>');
                if (close > 0)
                {
                    if (i > segStart)
                    {
                        spans.Add(new StyledSpan(text[segStart..i].ToString(), SyntaxPalette.Comment));
                    }

                    spans.Add(new StyledSpan(text[i..(i + close + 1)].ToString(), SyntaxPalette.DocTag));
                    i += close + 1;
                    segStart = i;
                    continue;
                }
            }

            i++;
        }

        if (segStart < text.Length)
        {
            spans.Add(new StyledSpan(text[segStart..].ToString(), SyntaxPalette.Comment));
        }
    }
}
