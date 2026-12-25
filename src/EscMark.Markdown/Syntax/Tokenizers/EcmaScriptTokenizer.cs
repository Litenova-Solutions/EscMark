using System.Runtime.CompilerServices;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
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
    public HighlightedLine TokenizeLine(ReadOnlyMemory<char> line, SyntaxLineState state, SpanSlabArena arena, int sourceOffsetBase = -1)
    {
        if (line.IsEmpty)
        {
            return new HighlightedLine { Spans = ReadOnlyMemory<StyledSpan>.Empty, NextState = state };
        }

        int mark = arena.Begin();
        bool inBlockComment = TokenizeSegment(line, state.InBlockComment, sourceOffsetBase, arena, ref mark);
        return new HighlightedLine
        {
            Spans = arena.Commit(mark),
            NextState = state.WithBlockComment(inBlockComment),
        };
    }

    private bool TokenizeSegment(
        ReadOnlyMemory<char> line,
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
                inBlockComment = ScanJsDocContinuation(ref cursor, arena, ref mark);
                continue;
            }

            if (cursor.StartsWith("//"))
            {
                cursor.FlushPlain(arena, ref mark);
                cursor.Emit(arena, ref mark, cursor.Position, cursor.Line.Length, SyntaxPalette.Comment);
                return false;
            }

            if (cursor.StartsWith("/*"))
            {
                inBlockComment = ScanJsDocStart(ref cursor, arena, ref mark);
                continue;
            }

            if (!TryScanToken(ref cursor, arena, ref mark))
            {
                cursor.Advance();
            }
        }

        cursor.FlushPlain(arena, ref mark);
        return inBlockComment;
    }

    private bool TryScanToken(ref LineCursor cursor, SpanSlabArena arena, ref int mark)
    {
        char ch = cursor.Current;
        if (ch == '`')
        {
            cursor.FlushPlain(arena, ref mark);
            cursor.Position = ScanTemplateLiteral(cursor.Source, cursor.Position, cursor.SourceOffsetBase, arena, ref mark);
            cursor.SyncPlainStart();
            return true;
        }

        if (ch is '"' or '\'')
        {
            cursor.ScanEscapedString(arena, ref mark, ch);
            return true;
        }

        if (ch == '@' && cursor.Peek(1) is { } next && char.IsAsciiLetter(next))
        {
            ScanDecorator(ref cursor, arena, ref mark);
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
            ScanIdentifier(ref cursor, arena, ref mark);
            return true;
        }

        return false;
    }

    private static void ScanDecorator(ref LineCursor cursor, SpanSlabArena arena, ref int mark)
    {
        cursor.FlushPlain(arena, ref mark);
        int start = cursor.Position;
        cursor.Advance();
        while (!cursor.IsEnd && LineCursor.IsIdentifierPart(cursor.Current))
        {
            cursor.Advance();
        }

        cursor.Emit(arena, ref mark, start, cursor.Position, SyntaxPalette.Type);
        cursor.SyncPlainStart();
    }

    private void ScanIdentifier(ref LineCursor cursor, SpanSlabArena arena, ref int mark)
    {
        int start = cursor.ScanIdentifierEnd();
        int end = cursor.Position;
        bool precededByDot = start > 0 && cursor.Line[start - 1] == '.';
        ReadOnlySpan<char> word = cursor.Line[start..end];

        if (ClassifyIdentifier(word, cursor, end, precededByDot) is { } style)
        {
            cursor.Position = start;
            cursor.FlushPlain(arena, ref mark);
            cursor.Emit(arena, ref mark, start, end, style);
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

    private int ScanTemplateLiteral(
        ReadOnlyMemory<char> lineMem,
        int start,
        int sourceOffsetBase,
        SpanSlabArena arena,
        ref int mark)
    {
        ReadOnlySpan<char> line = lineMem.Span;
        int i = start + 1;
        int segStart = start;

        while (i < line.Length)
        {
            char ch = line[i];
            if (ch == '\\' && i + 1 < line.Length)
            {
                InterpolatedStringScanner.FlushStringSegment(lineMem, segStart, i, sourceOffsetBase, arena, ref mark);
                EmitSlice(lineMem, i, 2, sourceOffsetBase, SyntaxPalette.Escape, arena, ref mark);
                i += 2;
                segStart = i;
                continue;
            }

            if (ch == '$' && i + 1 < line.Length && line[i + 1] == '{')
            {
                InterpolatedStringScanner.FlushStringSegment(lineMem, segStart, i, sourceOffsetBase, arena, ref mark);
                EmitSlice(lineMem, i, 2, sourceOffsetBase, SyntaxPalette.Escape, arena, ref mark);
                int exprStart = i + 2;
                int closeBrace = InterpolatedStringScanner.FindMatchingBrace(line, exprStart);
                if (closeBrace > exprStart)
                {
                    int exprBase = sourceOffsetBase >= 0 ? sourceOffsetBase + exprStart : -1;
                    TokenizeSegment(lineMem.Slice(exprStart, closeBrace - exprStart), inBlockComment: false, exprBase, arena, ref mark);
                }

                i = closeBrace;
                if (i < line.Length && line[i] == '}')
                {
                    EmitSlice(lineMem, i, 1, sourceOffsetBase, SyntaxPalette.Escape, arena, ref mark);
                    i++;
                }

                segStart = i;
                continue;
            }

            if (ch == '`')
            {
                EmitSlice(lineMem, segStart, i + 1 - segStart, sourceOffsetBase, SyntaxPalette.String, arena, ref mark);
                return i + 1;
            }

            i++;
        }

        InterpolatedStringScanner.FlushStringSegment(lineMem, segStart, line.Length, sourceOffsetBase, arena, ref mark);
        return line.Length;
    }

    private static bool ScanJsDocContinuation(ref LineCursor cursor, SpanSlabArena arena, ref int mark)
    {
        int endIdx = cursor.Remaining.IndexOf("*/", StringComparison.Ordinal);
        int baseOffset = cursor.SourceOffsetBase >= 0 ? cursor.SourceOffsetBase + cursor.Position : -1;
        if (endIdx < 0)
        {
            HighlightJsDocComment(cursor.Source.Slice(cursor.Position), baseOffset, arena, ref mark);
            cursor.Position = cursor.Line.Length;
            cursor.SyncPlainStart();
            return true;
        }

        int len = endIdx + 2;
        HighlightJsDocComment(cursor.Source.Slice(cursor.Position, len), baseOffset, arena, ref mark);
        cursor.Position += len;
        cursor.SyncPlainStart();
        return false;
    }

    private static bool ScanJsDocStart(ref LineCursor cursor, SpanSlabArena arena, ref int mark)
    {
        cursor.FlushPlain(arena, ref mark);
        int endIdx = cursor.Line[(cursor.Position + 2)..].IndexOf("*/", StringComparison.Ordinal);
        int baseOffset = cursor.SourceOffsetBase >= 0 ? cursor.SourceOffsetBase + cursor.Position : -1;
        if (endIdx < 0)
        {
            HighlightJsDocComment(cursor.Source.Slice(cursor.Position), baseOffset, arena, ref mark);
            cursor.Position = cursor.Line.Length;
            cursor.SyncPlainStart();
            return true;
        }

        int len = endIdx + 4;
        HighlightJsDocComment(cursor.Source.Slice(cursor.Position, len), baseOffset, arena, ref mark);
        cursor.Position += len;
        cursor.SyncPlainStart();
        return false;
    }

    private static void HighlightJsDocComment(ReadOnlyMemory<char> textMem, int sourceOffsetBase, SpanSlabArena arena, ref int mark)
    {
        ReadOnlySpan<char> text = textMem.Span;
        int i = 0;
        int segStart = 0;
        while (i < text.Length)
        {
            int nextAt = text[i..].IndexOf('@');
            if (nextAt < 0)
            {
                break;
            }

            i += nextAt;
            if (i + 1 < text.Length && char.IsAsciiLetter(text[i + 1]))
            {
                if (i > segStart)
                {
                    EmitSlice(textMem, segStart, i - segStart, sourceOffsetBase, SyntaxPalette.Comment, arena, ref mark);
                }

                int start = i++;
                while (i < text.Length && char.IsAsciiLetter(text[i]))
                {
                    i++;
                }

                EmitSlice(textMem, start, i - start, sourceOffsetBase, SyntaxPalette.DocTag, arena, ref mark);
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
