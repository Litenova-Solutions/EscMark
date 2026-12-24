using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Styling;
using EscMark.Markdown.Syntax;
using Markdig;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace EscMark.Markdown.Parsing;

/// <summary>
/// Parses CommonMark and GitHub Flavored Markdown into a width-independent <see cref="ParsedMarkdown"/>.
/// </summary>
internal sealed class MarkdownParser
{
    private static readonly Markdig.MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UsePipeTables()
        .UseTaskLists()
        .UseEmphasisExtras()
        .UseAutoLinks()
        .Build();

    private readonly CodeBlockParser _codeBlocks;
    private readonly ListBlockParser _lists;

    public MarkdownParser(SyntaxHighlighter syntaxHighlighter)
    {
        ArgumentNullException.ThrowIfNull(syntaxHighlighter);
        _codeBlocks = new CodeBlockParser(syntaxHighlighter);
        _lists = new ListBlockParser(this);
    }

    public ParsedMarkdown Parse(string markdown)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        if (markdown.Length == 0)
        {
            return ParsedMarkdown.Empty;
        }

        Markdig.Syntax.MarkdownDocument ast = Markdig.Markdown.Parse(markdown, Pipeline);
        List<MarkdownBlock> blocks = [];
        DocumentLinkCollector links = new();
        InlineSpanCollector inlines = new(markdown, links);

        ParseContainer(ast, inlines, blocks, blockquoteDepth: 0, listDepth: 0);

        while (blocks.Count > 0 && blocks[^1] is MarkdownBlock.BlankLine)
        {
            blocks.RemoveAt(blocks.Count - 1);
        }

        return new ParsedMarkdown
        {
            Blocks = blocks,
            Links = links.BuildUniqueList(),
        };
    }

    internal void ParseContainer(
        ContainerBlock container,
        InlineSpanCollector inlines,
        List<MarkdownBlock> blocks,
        int blockquoteDepth,
        int listDepth)
    {
        foreach (Block block in container)
        {
            switch (block)
            {
                case HeadingBlock heading:
                    EnsureBlockSpacing(blocks, blockquoteDepth, heading.Span.Start);
                    AppendHeading(heading, inlines, blocks, blockquoteDepth);
                    break;
                case ParagraphBlock paragraph:
                    EnsureBlockSpacing(blocks, blockquoteDepth, paragraph.Span.Start);
                    AppendParagraph(paragraph, inlines, blocks, blockquoteDepth, prefix: null, listMarkerWidth: 0);
                    break;
                case QuoteBlock quote:
                    EnsureBlockSpacing(blocks, blockquoteDepth, quote.Span.Start);
                    ParseContainer(quote, inlines, blocks, blockquoteDepth + 1, listDepth);
                    break;
                case ListBlock list:
                    if (listDepth == 0)
                    {
                        EnsureBlockSpacing(blocks, blockquoteDepth, list.Span.Start);
                    }

                    _lists.Parse(list, inlines, blocks, blockquoteDepth, listDepth);
                    break;
                case FencedCodeBlock fenced:
                    EnsureBlockSpacing(blocks, blockquoteDepth, fenced.Span.Start);
                    AppendCodeBlock(fenced, fenced.Info ?? string.Empty, blocks, blockquoteDepth);
                    break;
                case CodeBlock indentedCode:
                    EnsureBlockSpacing(blocks, blockquoteDepth, indentedCode.Span.Start);
                    AppendCodeBlock(indentedCode, string.Empty, blocks, blockquoteDepth);
                    break;
                case ThematicBreakBlock rule:
                    EnsureBlockSpacing(blocks, blockquoteDepth, rule.Span.Start);
                    blocks.Add(new MarkdownBlock.HorizontalRule
                    {
                        BlockquoteDepth = blockquoteDepth,
                        SourceOffset = rule.Span.Start,
                        SourceLine = rule.Line + 1,
                    });
                    break;
                case Table table:
                    EnsureBlockSpacing(blocks, blockquoteDepth, table.Span.Start);
                    blocks.Add(TableBlockParser.Parse(table, inlines, blockquoteDepth));
                    break;
                case HtmlBlock html:
                    EnsureBlockSpacing(blocks, blockquoteDepth, html.Span.Start);
                    AppendHtmlBlock(html, blocks, blockquoteDepth);
                    break;
                case ContainerBlock nested:
                    ParseContainer(nested, inlines, blocks, blockquoteDepth, listDepth);
                    break;
            }
        }
    }

    internal void AppendCodeBlock(LeafBlock codeBlock, string info, List<MarkdownBlock> blocks, int blockquoteDepth)
        => blocks.Add(_codeBlocks.Parse(codeBlock, info, blockquoteDepth));

    internal void AppendParagraph(
        ParagraphBlock paragraph,
        InlineSpanCollector inlines,
        List<MarkdownBlock> blocks,
        int blockquoteDepth,
        List<StyledSpan>? prefix,
        int listMarkerWidth)
    {
        if (prefix is null && TryParseStandaloneImage(paragraph, inlines, blockquoteDepth) is { } imageBlock)
        {
            blocks.Add(imageBlock);
            return;
        }

        List<List<StyledSpan>> hardLines = [[]];
        if (prefix is not null)
        {
            hardLines[0].AddRange(prefix);
        }

        inlines.CollectMultiline(paragraph.Inline, Abstractions.Styling.TextStyle.Default, linkTarget: null, hardLines);

        for (int i = 0; i < hardLines.Count; i++)
        {
            List<StyledSpan> line = hardLines[i];
            if (i > 0 && listMarkerWidth > 0)
            {
                line.Insert(0, new StyledSpan(new string(' ', listMarkerWidth), Abstractions.Styling.TextStyle.Default));
            }

            blocks.Add(new MarkdownBlock.StyledText
            {
                Spans = line,
                BlockquoteDepth = blockquoteDepth,
                ListMarkerWidth = listMarkerWidth,
                SourceOffset = paragraph.Span.Start,
                SourceLine = paragraph.Line + 1 + i,
            });
        }
    }

    internal static void EnsureBlockSpacing(List<MarkdownBlock> blocks, int blockquoteDepth, int sourceOffset)
    {
        if (blocks.Count > 0 && blocks[^1] is not MarkdownBlock.BlankLine)
        {
            blocks.Add(new MarkdownBlock.BlankLine
            {
                BlockquoteDepth = blockquoteDepth,
                SourceOffset = sourceOffset,
            });
        }
    }

    private static MarkdownBlock.Image? TryParseStandaloneImage(
        ParagraphBlock paragraph,
        InlineSpanCollector inlines,
        int blockquoteDepth)
    {
        LinkInline? single = FindSingleLinkInline(paragraph.Inline);
        if (single is null)
        {
            return null;
        }

        LinkInline imageInline;
        string? outerLinkUrl;
        if (single.IsImage)
        {
            imageInline = single;
            outerLinkUrl = null;
        }
        else
        {
            LinkInline? nested = FindSingleLinkInline(single);
            if (nested is null || !nested.IsImage)
            {
                return null;
            }

            imageInline = nested;
            outerLinkUrl = string.IsNullOrEmpty(single.Url) ? null : single.Url;
        }

        string imgUrl = imageInline.Url ?? string.Empty;
        if (imgUrl.Length == 0)
        {
            return null;
        }

        string altText = InlineSpanCollector.ExtractInlineText(imageInline);
        if (outerLinkUrl is not null)
        {
            inlines.RegisterLink(altText, outerLinkUrl);
        }

        return new MarkdownBlock.Image
        {
            Source = imgUrl,
            AltText = altText,
            LinkTarget = outerLinkUrl,
            SourceOffset = paragraph.Span.Start,
            SourceLine = paragraph.Line + 1,
            BlockquoteDepth = blockquoteDepth,
        };
    }

    private static LinkInline? FindSingleLinkInline(ContainerInline? container)
    {
        if (container is null)
        {
            return null;
        }

        LinkInline? candidate = null;
        foreach (Inline inline in container)
        {
            if (inline is LiteralInline literal && literal.Content.AsSpan().IsWhiteSpace())
            {
                continue;
            }

            if (inline is LineBreakInline lineBreak && !lineBreak.IsHard)
            {
                continue;
            }

            if (inline is LinkInline link && candidate is null)
            {
                candidate = link;
                continue;
            }

            return null;
        }

        return candidate;
    }

    private static void AppendHeading(HeadingBlock heading, InlineSpanCollector inlines, List<MarkdownBlock> blocks, int blockquoteDepth)
    {
        byte level = (byte)Math.Clamp(heading.Level, 1, 6);
        List<StyledSpan> spans = [];
        inlines.Collect(heading.Inline, MarkdownStyles.ForHeadingLevel(level), linkTarget: null, spans);
        blocks.Add(new MarkdownBlock.Heading
        {
            Spans = spans,
            Level = level,
            BlockquoteDepth = blockquoteDepth,
            SourceOffset = heading.Span.Start,
            SourceLine = heading.Line + 1,
        });
    }

    private static void AppendHtmlBlock(HtmlBlock html, List<MarkdownBlock> blocks, int blockquoteDepth)
    {
        for (int i = 0; i < html.Lines.Count; i++)
        {
            Markdig.Helpers.StringLine sl = html.Lines.Lines[i];
            string lineText = sl.Slice.ToString();
            if (lineText.Length == 0 && i == html.Lines.Count - 1)
            {
                continue;
            }

            SourceRange? sourceRange = sl.Slice.Start >= 0
                ? new SourceRange(sl.Slice.Start, sl.Slice.Length)
                : null;
            blocks.Add(new MarkdownBlock.StyledText
            {
                Spans = [new StyledSpan(lineText, MarkdownStyles.RawHtml, Source: sourceRange)],
                BlockquoteDepth = blockquoteDepth,
                ListMarkerWidth = 0,
                SourceOffset = sourceRange?.Start ?? html.Span.Start,
                SourceLine = html.Line + 1 + i,
            });
        }
    }
}
