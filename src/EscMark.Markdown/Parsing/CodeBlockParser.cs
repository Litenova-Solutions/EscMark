using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Syntax;
using EscMark.Markdown.Styling;
using EscMark.Markdown.Syntax;

namespace EscMark.Markdown.Parsing;

/// <summary>
/// Highlights fenced and indented code blocks directly from source line slices into a <see cref="SpanSlabArena"/> in one pass.
/// </summary>
internal sealed class CodeBlockParser
{
    private readonly SyntaxHighlighter _syntaxHighlighter;

    public CodeBlockParser(SyntaxHighlighter syntaxHighlighter)
    {
        ArgumentNullException.ThrowIfNull(syntaxHighlighter);
        _syntaxHighlighter = syntaxHighlighter;
    }

    internal MarkdownBlock.CodeFence ParseFromSlices(
        string source,
        ReadOnlySpan<(int Start, int Length)> lineSlices,
        string info,
        SpanSlabArena arena,
        int blockquoteDepth,
        int sourceOffset,
        int sourceLine)
    {
        string langLabel = ExtractLanguageLabel(info);
        SyntaxLanguage language = SyntaxLanguage.Parse(langLabel);
        int lineCount = lineSlices.Length;

        StyledTextRow[] highlighted = lineCount == 0 ? [] : new StyledTextRow[lineCount];
        SyntaxLineState state = SyntaxLineState.Initial;
        ReadOnlyMemory<char> sourceMem = source.AsMemory();

        for (int i = 0; i < lineCount; i++)
        {
            (int start, int length) = lineSlices[i];
            ReadOnlyMemory<char> lineMem = length > 0 ? sourceMem.Slice(start, length) : ReadOnlyMemory<char>.Empty;
            HighlightedLine hl = _syntaxHighlighter.HighlightLine(lineMem, language, state, arena, sourceOffsetBase: start);
            state = hl.NextState;
            highlighted[i] = new StyledTextRow { Spans = hl.Spans };
        }

        string rawCode = BuildRawCode(source, lineSlices);

        return new MarkdownBlock.CodeFence
        {
            LanguageLabel = langLabel,
            RawCode = rawCode,
            Lines = highlighted,
            BlockquoteDepth = blockquoteDepth,
            SourceOffset = sourceOffset,
            SourceLine = sourceLine,
        };
    }

    private static string BuildRawCode(string source, ReadOnlySpan<(int Start, int Length)> lineSlices)
    {
        int count = lineSlices.Length;
        if (count == 0)
        {
            return string.Empty;
        }

        if (count == 1)
        {
            return lineSlices[0].Length == 0 ? string.Empty : source.Substring(lineSlices[0].Start, lineSlices[0].Length);
        }

        int totalLen = count - 1;
        for (int i = 0; i < count; i++)
        {
            totalLen += lineSlices[i].Length;
        }

        char[] buf = new char[totalLen];
        int pos = 0;
        ReadOnlySpan<char> srcSpan = source.AsSpan();
        for (int i = 0; i < count; i++)
        {
            if (i > 0)
            {
                buf[pos++] = '\n';
            }

            int len = lineSlices[i].Length;
            if (len > 0)
            {
                srcSpan.Slice(lineSlices[i].Start, len).CopyTo(buf.AsSpan(pos, len));
                pos += len;
            }
        }

        return new string(buf, 0, pos);
    }

    private static string ExtractLanguageLabel(string info)
    {
        ReadOnlySpan<char> trimmed = info.AsSpan().Trim();
        if (trimmed.IsEmpty)
        {
            return string.Empty;
        }

        int spaceIdx = trimmed.IndexOf(' ');
        return spaceIdx > 0 ? trimmed[..spaceIdx].ToString() : trimmed.ToString();
    }
}
