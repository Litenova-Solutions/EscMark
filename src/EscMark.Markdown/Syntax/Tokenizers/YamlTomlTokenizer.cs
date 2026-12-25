using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Syntax.Tokenizers;

/// <summary>
/// Tokenizes single YAML or TOML configuration lines directly into a <see cref="SpanSlabArena"/>.
/// </summary>
internal sealed class YamlTomlTokenizer : ILanguageTokenizer
{
    public HighlightedLine TokenizeLine(ReadOnlyMemory<char> line, SyntaxLineState state, SpanSlabArena arena, int sourceOffsetBase = -1)
    {
        ReadOnlySpan<char> span = line.Span;
        if (span.IsEmpty)
        {
            return new HighlightedLine { Spans = ReadOnlyMemory<StyledSpan>.Empty, NextState = state };
        }

        ReadOnlySpan<char> trimmed = span.TrimStart();
        if (trimmed.StartsWith('#'))
        {
            return SingleSpan(line, SyntaxPalette.Comment, state, arena, sourceOffsetBase);
        }

        if (trimmed.StartsWith('[') && trimmed.TrimEnd().EndsWith(']'))
        {
            return SingleSpan(line, SyntaxPalette.DiffHeader, state, arena, sourceOffsetBase);
        }

        int sep = span.IndexOfAny(':', '=');
        if (sep <= 0)
        {
            return SingleSpan(line, SyntaxPalette.Plain, state, arena, sourceOffsetBase);
        }

        int mark = arena.Begin();
        Emit(line, 0, sep, SyntaxPalette.Property, sourceOffsetBase, arena, ref mark);
        Emit(line, sep, 1, SyntaxPalette.Plain, sourceOffsetBase, arena, ref mark);

        int restStart = sep + 1;
        if (restStart < span.Length)
        {
            ReadOnlySpan<char> rest = span[restStart..];
            Emit(line, restStart, rest.Length, ClassifyValue(rest.Trim()), sourceOffsetBase, arena, ref mark);
        }

        return new HighlightedLine { Spans = arena.Commit(mark), NextState = state };
    }

    private static TextStyle ClassifyValue(ReadOnlySpan<char> trimmed)
    {
        if (trimmed is "true" or "false" or "null")
        {
            return SyntaxPalette.Keyword;
        }

        if (trimmed.Length > 0 && trimmed[0] is '"' or '\'')
        {
            return SyntaxPalette.String;
        }

        if (trimmed.Length > 0 && char.IsAsciiDigit(trimmed[0]))
        {
            return SyntaxPalette.Number;
        }

        return SyntaxPalette.Plain;
    }

    private static void Emit(
        ReadOnlyMemory<char> line,
        int start,
        int len,
        TextStyle style,
        int sourceOffsetBase,
        SpanSlabArena arena,
        ref int mark)
    {
        SourceRange? range = sourceOffsetBase >= 0 ? new SourceRange(sourceOffsetBase + start, len) : null;
        arena.Add(new StyledSpan(line.Slice(start, len), style, null, range), ref mark);
    }

    private static HighlightedLine SingleSpan(
        ReadOnlyMemory<char> line,
        TextStyle style,
        SyntaxLineState state,
        SpanSlabArena arena,
        int sourceOffsetBase)
    {
        SourceRange? range = sourceOffsetBase >= 0 ? new SourceRange(sourceOffsetBase, line.Length) : null;
        return new HighlightedLine
        {
            Spans = arena.Single(new StyledSpan(line, style, null, range)),
            NextState = state,
        };
    }
}
