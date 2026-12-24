using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Syntax;
using EscMark.Markdown.Styling;
using EscMark.Markdown.Tables;

namespace EscMark.Markdown.Syntax;

/// <summary>
/// Highlights raw Markdown editor lines, including inline formatting, pipe tables, and backtick/tilde fenced code blocks.
/// </summary>
internal sealed class EditorMarkdownHighlighter
{
    private readonly SyntaxHighlighter _syntaxHighlighter;
    private readonly BlockLineHighlighter _blockHighlighter;

    public EditorMarkdownHighlighter(SyntaxHighlighter syntaxHighlighter)
    {
        ArgumentNullException.ThrowIfNull(syntaxHighlighter);
        _syntaxHighlighter = syntaxHighlighter;
        _blockHighlighter = new BlockLineHighlighter(new InlineMarkdownHighlighter());
    }

    public IReadOnlyList<StyledTextRow> HighlightDocument(IReadOnlyList<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        List<StyledTextRow> result = new(lines.Count);
        SyntaxLineState state = SyntaxLineState.Initial;

        for (int i = 0; i < lines.Count; i++)
        {
            ReadOnlySpan<char> line = lines[i].AsSpan();
            EditorLineContext context = BuildLineContext(lines, i, state);
            HighlightedLine highlighted = HighlightLine(line, state, context);
            state = highlighted.NextState;
            result.Add(new StyledTextRow { Spans = highlighted.Spans });
        }

        return result;
    }

    public HighlightedLine HighlightLine(ReadOnlySpan<char> line, SyntaxLineState state, EditorLineContext? context = null)
    {
        if (state.InCodeFence)
        {
            if (GfmTableSyntax.IsFenceClose(line, state.FenceMarker, state.FenceLength))
            {
                return new HighlightedLine
                {
                    Spans = [new StyledSpan(line.ToString(), MarkdownStyles.Fence)],
                    NextState = state.ExitCodeFence(),
                };
            }

            return _syntaxHighlighter.HighlightLine(line, state.FenceLanguage, state);
        }

        if (GfmTableSyntax.TryMatchFenceOpen(line, out char marker, out int length))
        {
            ReadOnlySpan<char> trimmed = line.TrimStart();
            ReadOnlySpan<char> info = trimmed[length..].Trim();
            SyntaxLanguage language = SyntaxLanguage.Parse(info);
            return new HighlightedLine
            {
                Spans = _blockHighlighter.HighlightFenceOpen(line, length),
                NextState = state.EnterCodeFence(marker, length, language),
            };
        }

        EditorLineContext effective = context ?? EditorLineContext.None;
        IReadOnlyList<StyledSpan> spans = effective.IsTableDelimiter
            ? _blockHighlighter.HighlightTableDelimiterRow(line)
            : effective.IsTableHeader
                ? _blockHighlighter.HighlightTableHeaderRow(line)
                : _blockHighlighter.HighlightMarkdownLine(line);

        return new HighlightedLine
        {
            Spans = spans,
            NextState = state,
        };
    }

    private static EditorLineContext BuildLineContext(IReadOnlyList<string> lines, int index, SyntaxLineState state)
    {
        if (state.InCodeFence)
        {
            return EditorLineContext.None;
        }

        ReadOnlySpan<char> line = lines[index].AsSpan();
        bool isDelimiter = line.Contains('|') && GfmTableSyntax.IsDelimiterRow(line);
        bool isHeader = !isDelimiter
            && index + 1 < lines.Count
            && line.Contains('|')
            && lines[index + 1].Contains('|')
            && GfmTableSyntax.IsDelimiterRow(lines[index + 1].AsSpan());

        if (!isDelimiter && !isHeader)
        {
            return EditorLineContext.None;
        }

        return new EditorLineContext
        {
            IsTableHeader = isHeader,
            IsTableDelimiter = isDelimiter,
        };
    }
}
