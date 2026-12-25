using System.Runtime.CompilerServices;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Syntax.Tokenizers;

/// <summary>
/// Declarative grammar-driven tokenizer for Rust, Go, Python, SQL, Bash, and CSS.
/// </summary>
internal sealed class GrammarDrivenTokenizer : ILanguageTokenizer
{
    private readonly LanguageGrammar _grammar;

    public GrammarDrivenTokenizer(LanguageGrammar grammar)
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
        LineCursor cursor = new(line, sourceOffsetBase);
        bool inBlockComment = state.InBlockComment;

        while (!cursor.IsEnd)
        {
            if (inBlockComment)
            {
                inBlockComment = cursor.TryScanBlockCommentContinuation(arena, ref mark, inBlockComment);
                continue;
            }

            if (_grammar.LineComment is { } lc && cursor.StartsWith(lc))
            {
                cursor.FlushPlain(arena, ref mark);
                cursor.Emit(arena, ref mark, cursor.Position, cursor.Line.Length, SyntaxPalette.Comment);
                return Result(arena.Commit(mark), state, inBlockComment: false);
            }

            if (_grammar.SupportsBlockComments && cursor.TryScanBlockCommentStart(arena, ref mark, out bool remainsOpen))
            {
                inBlockComment = remainsOpen;
                continue;
            }

            char ch = cursor.Current;
            if (ch == '"'
                || (ch == '\'' && _grammar.SupportsSingleQuoteStrings)
                || (ch == '`' && _grammar.SupportsBacktickStrings))
            {
                cursor.ScanEscapedString(arena, ref mark, ch);
                continue;
            }

            if (char.IsAsciiDigit(ch) && (cursor.Position == 0 || !LineCursor.IsIdentifierPart(cursor.Line[cursor.Position - 1])))
            {
                cursor.FlushPlain(arena, ref mark);
                int endPos = cursor.ScanNumberEnd(cursor.Position);
                cursor.Emit(arena, ref mark, cursor.Position, endPos, SyntaxPalette.Number);
                cursor.Position = endPos;
                cursor.SyncPlainStart();
                continue;
            }

            if (LineCursor.IsIdentifierStart(ch))
            {
                ScanIdentifier(ref cursor, arena, ref mark);
                continue;
            }

            cursor.Advance();
        }

        cursor.FlushPlain(arena, ref mark);
        return Result(arena.Commit(mark), state, inBlockComment);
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

        if (_grammar.TypeLookup.Contains(word))
        {
            return SyntaxPalette.Interface;
        }

        if (precededByDot)
        {
            return SyntaxPalette.Property;
        }

        if (word.Length > 1 && char.IsAsciiLetterUpper(word[0]) && LineCursor.HasLowerCase(word))
        {
            return SyntaxPalette.Type;
        }

        return null;
    }

    private static HighlightedLine Result(ReadOnlyMemory<StyledSpan> spans, SyntaxLineState state, bool inBlockComment)
        => new()
        {
            Spans = spans,
            NextState = state.WithBlockComment(inBlockComment),
        };
}
