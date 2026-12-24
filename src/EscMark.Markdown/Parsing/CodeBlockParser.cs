using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Syntax;
using EscMark.Markdown.Syntax;
using Markdig.Syntax;

namespace EscMark.Markdown.Parsing;

/// <summary>
/// Parses fenced and indented Markdig code blocks into pre-highlighted <see cref="MarkdownBlock.CodeFence"/> blocks.
/// </summary>
internal sealed class CodeBlockParser
{
    private readonly SyntaxHighlighter _syntaxHighlighter;

    public CodeBlockParser(SyntaxHighlighter syntaxHighlighter)
    {
        ArgumentNullException.ThrowIfNull(syntaxHighlighter);
        _syntaxHighlighter = syntaxHighlighter;
    }

    internal MarkdownBlock.CodeFence Parse(LeafBlock codeBlock, string info, int blockquoteDepth)
    {
        string rawCode = codeBlock.Lines.ToString();
        string langLabel = ExtractLanguageLabel(info);
        SyntaxLanguage language = SyntaxLanguage.Parse(langLabel);
        IReadOnlyList<StyledTextRow> rawHighlighted = _syntaxHighlighter.HighlightBlock(rawCode, language);
        List<StyledTextRow> highlighted = AttachSourceOffsets(codeBlock, rawHighlighted);

        return new MarkdownBlock.CodeFence
        {
            LanguageLabel = langLabel,
            RawCode = rawCode.TrimEnd('\r', '\n'),
            Lines = highlighted,
            BlockquoteDepth = blockquoteDepth,
            SourceOffset = codeBlock.Span.Start,
            SourceLine = codeBlock.Line + 1,
        };
    }

    private static string ExtractLanguageLabel(string info)
    {
        string trimmed = info.Trim();
        int spaceIdx = trimmed.IndexOf(' ');
        return spaceIdx > 0 ? trimmed[..spaceIdx] : trimmed;
    }

    private static List<StyledTextRow> AttachSourceOffsets(LeafBlock codeBlock, IReadOnlyList<StyledTextRow> rawRows)
    {
        List<StyledTextRow> result = new(rawRows.Count);
        int astLineCount = codeBlock.Lines.Count;

        for (int i = 0; i < rawRows.Count; i++)
        {
            IReadOnlyList<StyledSpan> spans = rawRows[i].Spans;
            int lineStart = i < astLineCount ? codeBlock.Lines.Lines[i].Slice.Start : -1;
            if (lineStart < 0)
            {
                result.Add(rawRows[i]);
                continue;
            }

            List<StyledSpan> copied = new(spans.Count);
            int col = 0;
            for (int s = 0; s < spans.Count; s++)
            {
                StyledSpan span = spans[s];
                copied.Add(span with { Source = new SourceRange(lineStart + col, span.Text.Length) });
                col += span.Text.Length;
            }

            result.Add(new StyledTextRow { Spans = copied });
        }

        return result;
    }
}
