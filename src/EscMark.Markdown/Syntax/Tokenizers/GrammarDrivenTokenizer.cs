using System.Runtime.CompilerServices;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Abstractions.Syntax;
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
    public HighlightedLine TokenizeLine(ReadOnlySpan<char> line, SyntaxLineState state)
    {
        List<StyledSpan> spans = [];
        LineCursor cursor = new(line);
        bool inBlockComment = state.InBlockComment;

        while (!cursor.IsEnd)
        {
            if (inBlockComment)
            {
                inBlockComment = cursor.TryScanBlockCommentContinuation(spans, inBlockComment);
                continue;
            }

            if (_grammar.LineComment is { } lc && cursor.StartsWith(lc))
            {
                cursor.FlushPlain(spans);
                cursor.Emit(spans, cursor.Position, line.Length, SyntaxPalette.Comment);
                return Result(spans, state, inBlockComment: false);
            }

            if (_grammar.SupportsBlockComments && cursor.TryScanBlockCommentStart(spans, out bool remainsOpen))
            {
                inBlockComment = remainsOpen;
                continue;
            }

            char ch = cursor.Current;
            if (ch == '"'
                || (ch == '\'' && _grammar.SupportsSingleQuoteStrings)
                || (ch == '`' && _grammar.SupportsBacktickStrings))
            {
                cursor.ScanEscapedString(spans, ch);
                continue;
            }

            if (char.IsAsciiDigit(ch) && (cursor.Position == 0 || !LineCursor.IsIdentifierPart(line[cursor.Position - 1])))
            {
                cursor.FlushPlain(spans);
                int endPos = cursor.ScanNumberEnd(cursor.Position);
                cursor.Emit(spans, cursor.Position, endPos, SyntaxPalette.Number);
                cursor.Position = endPos;
                cursor.SyncPlainStart();
                continue;
            }

            if (LineCursor.IsIdentifierStart(ch))
            {
                ScanIdentifier(ref cursor, spans);
                continue;
            }

            cursor.Advance();
        }

        cursor.FlushPlain(spans);
        return Result(spans, state, inBlockComment);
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

    private static HighlightedLine Result(List<StyledSpan> spans, SyntaxLineState state, bool inBlockComment)
        => new()
        {
            Spans = spans,
            NextState = state.WithBlockComment(inBlockComment),
        };
}
