using System.Runtime.CompilerServices;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Syntax.Tokenizers;

/// <summary>
/// Tokenizer for C# source lines, including preprocessor directives, interpolated/verbatim strings, and XML doc comments.
/// </summary>
internal sealed class CSharpTokenizer : ILanguageTokenizer
{
    private readonly LanguageGrammar _grammar = LanguageGrammarCatalog.CSharp;

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public HighlightedLine TokenizeLine(ReadOnlyMemory<char> line, SyntaxLineState state, SpanSlabArena arena, int sourceOffsetBase = -1)
    {
        ReadOnlySpan<char> span = line.Span;
        if (span.IsEmpty)
        {
            return new HighlightedLine { Spans = ReadOnlyMemory<StyledSpan>.Empty, NextState = state };
        }

        if (!state.InBlockComment && span.TrimStart().StartsWith('#'))
        {
            SourceRange? range = sourceOffsetBase >= 0 ? new SourceRange(sourceOffsetBase, span.Length) : null;
            return new HighlightedLine
            {
                Spans = arena.Single(new StyledSpan(line, SyntaxPalette.Preprocessor, null, range)),
                NextState = state,
            };
        }

        int mark = arena.Begin();
        bool isUsingOrNamespace = !state.InBlockComment && LineCursor.StartsWithUsingOrNamespace(span.TrimStart());
        bool inBlockComment = TokenizeSegment(line, isUsingOrNamespace, state.InBlockComment, sourceOffsetBase, arena, ref mark);
        return new HighlightedLine
        {
            Spans = arena.Commit(mark),
            NextState = state.WithBlockComment(inBlockComment),
        };
    }

    private bool TokenizeSegment(
        ReadOnlyMemory<char> line,
        bool isUsingOrNamespace,
        bool inBlockComment,
        int sourceOffsetBase,
        SpanSlabArena arena,
        ref int mark)
    {
        LineCursor cursor = new(line, sourceOffsetBase);
        while (!cursor.IsEnd)
        {
            if (inBlockComment)
            {
                inBlockComment = cursor.TryScanBlockCommentContinuation(arena, ref mark, inBlockComment);
                continue;
            }

            if (cursor.StartsWith("///"))
            {
                cursor.FlushPlain(arena, ref mark);
                HighlightXmlDocComment(line.Slice(cursor.Position), sourceOffsetBase >= 0 ? sourceOffsetBase + cursor.Position : -1, arena, ref mark);
                return false;
            }

            if (cursor.StartsWith("//"))
            {
                cursor.FlushPlain(arena, ref mark);
                cursor.Emit(arena, ref mark, cursor.Position, cursor.Line.Length, SyntaxPalette.Comment);
                return false;
            }

            if (cursor.TryScanBlockCommentStart(arena, ref mark, out bool remainsOpen))
            {
                inBlockComment = remainsOpen;
                continue;
            }

            if (!TryScanToken(ref cursor, isUsingOrNamespace, arena, ref mark))
            {
                cursor.Advance();
            }
        }

        cursor.FlushPlain(arena, ref mark);
        return inBlockComment;
    }

    private bool TryScanToken(ref LineCursor cursor, bool isUsingOrNamespace, SpanSlabArena arena, ref int mark)
    {
        if (TryStartString(cursor.Line, cursor.Position, out bool isInterpolated, out bool isVerbatim, out int quoteStart))
        {
            cursor.FlushPlain(arena, ref mark);
            cursor.Position = ScanString(cursor.Source, cursor.Position, quoteStart, isInterpolated, isVerbatim, cursor.SourceOffsetBase, arena, ref mark);
            cursor.SyncPlainStart();
            return true;
        }

        char ch = cursor.Current;
        if (ch == '\'')
        {
            cursor.FlushPlain(arena, ref mark);
            int endPos = cursor.ScanQuotedEnd(cursor.Position, '\'');
            cursor.Emit(arena, ref mark, cursor.Position, endPos, SyntaxPalette.String);
            cursor.Position = endPos;
            cursor.SyncPlainStart();
            return true;
        }

        if (char.IsAsciiDigit(ch) && (cursor.Position == 0 || !LineCursor.IsIdentifierPart(cursor.Line[cursor.Position - 1])))
        {
            cursor.FlushPlain(arena, ref mark);
            int endPos = cursor.ScanNumberEnd(cursor.Position);
            cursor.Emit(arena, ref mark, cursor.Position, endPos, SyntaxPalette.Number);
            cursor.Position = endPos;
            cursor.SyncPlainStart();
            return true;
        }

        if (LineCursor.IsIdentifierStart(ch))
        {
            ScanIdentifier(ref cursor, isUsingOrNamespace, arena, ref mark);
            return true;
        }

        return false;
    }

    private void ScanIdentifier(ref LineCursor cursor, bool isUsingOrNamespace, SpanSlabArena arena, ref int mark)
    {
        int start = cursor.ScanIdentifierEnd();
        int end = cursor.Position;
        bool precededByDot = start > 0 && cursor.Line[start - 1] == '.';
        ReadOnlySpan<char> word = cursor.Line[start..end];

        if (ClassifyIdentifier(word, cursor, start, end, precededByDot, isUsingOrNamespace) is { } style)
        {
            cursor.Position = start;
            cursor.FlushPlain(arena, ref mark);
            cursor.Emit(arena, ref mark, start, end, style);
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
        ReadOnlyMemory<char> lineMem,
        int tokenStart,
        int quoteStart,
        bool isInterpolated,
        bool isVerbatim,
        int sourceOffsetBase,
        SpanSlabArena arena,
        ref int mark)
    {
        ReadOnlySpan<char> line = lineMem.Span;
        int i = quoteStart + 1;
        int segStart = tokenStart;

        while (i < line.Length)
        {
            char ch = line[i];
            if (!isVerbatim && ch == '\\' && i + 1 < line.Length)
            {
                InterpolatedStringScanner.FlushStringSegment(lineMem, segStart, i, sourceOffsetBase, arena, ref mark);
                EmitSlice(lineMem, i, 2, sourceOffsetBase, SyntaxPalette.Escape, arena, ref mark);
                i += 2;
                segStart = i;
                continue;
            }

            if (isVerbatim && ch == '"' && i + 1 < line.Length && line[i + 1] == '"')
            {
                InterpolatedStringScanner.FlushStringSegment(lineMem, segStart, i, sourceOffsetBase, arena, ref mark);
                EmitSlice(lineMem, i, 2, sourceOffsetBase, SyntaxPalette.Escape, arena, ref mark);
                i += 2;
                segStart = i;
                continue;
            }

            if (isInterpolated && ch == '{')
            {
                i = HandleInterpolation(lineMem, i, ref segStart, sourceOffsetBase, arena, ref mark);
                continue;
            }

            if (isInterpolated && ch == '}' && i + 1 < line.Length && line[i + 1] == '}')
            {
                InterpolatedStringScanner.FlushStringSegment(lineMem, segStart, i, sourceOffsetBase, arena, ref mark);
                EmitSlice(lineMem, i, 2, sourceOffsetBase, SyntaxPalette.Escape, arena, ref mark);
                i += 2;
                segStart = i;
                continue;
            }

            if (ch == '"')
            {
                EmitSlice(lineMem, segStart, i + 1 - segStart, sourceOffsetBase, SyntaxPalette.String, arena, ref mark);
                return i + 1;
            }

            i++;
        }

        InterpolatedStringScanner.FlushStringSegment(lineMem, segStart, line.Length, sourceOffsetBase, arena, ref mark);
        return line.Length;
    }

    private int HandleInterpolation(
        ReadOnlyMemory<char> lineMem,
        int index,
        ref int segStart,
        int sourceOffsetBase,
        SpanSlabArena arena,
        ref int mark)
    {
        ReadOnlySpan<char> line = lineMem.Span;
        InterpolatedStringScanner.FlushStringSegment(lineMem, segStart, index, sourceOffsetBase, arena, ref mark);
        if (index + 1 < line.Length && line[index + 1] == '{')
        {
            EmitSlice(lineMem, index, 2, sourceOffsetBase, SyntaxPalette.Escape, arena, ref mark);
            segStart = index + 2;
            return segStart;
        }

        EmitSlice(lineMem, index, 1, sourceOffsetBase, SyntaxPalette.Escape, arena, ref mark);
        int exprStart = index + 1;
        int closeBrace = InterpolatedStringScanner.FindMatchingBrace(line, exprStart);
        ReadOnlyMemory<char> exprMem = lineMem.Slice(exprStart, closeBrace - exprStart);
        ReadOnlySpan<char> expr = exprMem.Span;
        int exprBase = sourceOffsetBase >= 0 ? sourceOffsetBase + exprStart : -1;
        int formatColon = expr.IndexOf(':');
        if (formatColon > 0)
        {
            TokenizeSegment(exprMem.Slice(0, formatColon), isUsingOrNamespace: false, inBlockComment: false, exprBase, arena, ref mark);
            EmitSlice(lineMem, exprStart + formatColon, expr.Length - formatColon, sourceOffsetBase, SyntaxPalette.Number, arena, ref mark);
        }
        else if (!expr.IsEmpty)
        {
            TokenizeSegment(exprMem, isUsingOrNamespace: false, inBlockComment: false, exprBase, arena, ref mark);
        }

        int i = closeBrace;
        if (i < line.Length && line[i] == '}')
        {
            EmitSlice(lineMem, i, 1, sourceOffsetBase, SyntaxPalette.Escape, arena, ref mark);
            i++;
        }

        segStart = i;
        return i;
    }

    private static void HighlightXmlDocComment(ReadOnlyMemory<char> textMem, int sourceOffsetBase, SpanSlabArena arena, ref int mark)
    {
        ReadOnlySpan<char> text = textMem.Span;
        int i = 0;
        int segStart = 0;
        while (i < text.Length)
        {
            int nextLt = text[i..].IndexOf('<');
            if (nextLt < 0)
            {
                break;
            }

            i += nextLt;
            int close = text[i..].IndexOf('>');
            if (close > 0)
            {
                if (i > segStart)
                {
                    EmitSlice(textMem, segStart, i - segStart, sourceOffsetBase, SyntaxPalette.Comment, arena, ref mark);
                }

                EmitSlice(textMem, i, close + 1, sourceOffsetBase, SyntaxPalette.DocTag, arena, ref mark);
                i += close + 1;
                segStart = i;
                continue;
            }

            i++;
        }

        if (segStart < text.Length)
        {
            EmitSlice(textMem, segStart, text.Length - segStart, sourceOffsetBase, SyntaxPalette.Comment, arena, ref mark);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void EmitSlice(
        ReadOnlyMemory<char> lineMem,
        int start,
        int length,
        int sourceOffsetBase,
        TextStyle style,
        SpanSlabArena arena,
        ref int mark)
    {
        SourceRange? range = sourceOffsetBase >= 0 ? new SourceRange(sourceOffsetBase + start, length) : null;
        arena.Add(new StyledSpan(lineMem.Slice(start, length), style, null, range), ref mark);
    }
}
