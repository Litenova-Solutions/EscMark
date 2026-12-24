using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Styling;
using Markdig.Syntax;

namespace EscMark.Markdown.Parsing;

/// <summary>
/// Parses ordered and unordered Markdig lists into flat styled text blocks with hanging indent widths.
/// </summary>
internal sealed class ListBlockParser
{
    private readonly MarkdownParser _owner;

    public ListBlockParser(MarkdownParser owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        _owner = owner;
    }

    internal void Parse(
        ListBlock list,
        InlineSpanCollector inlines,
        List<MarkdownBlock> blocks,
        int blockquoteDepth,
        int listDepth)
    {
        int ordinal = 1;
        if (list.IsOrdered && !string.IsNullOrEmpty(list.OrderedStart) && int.TryParse(list.OrderedStart, out int startNum))
        {
            ordinal = startNum;
        }

        string indent = listDepth > 0 ? new string(' ', listDepth * 2) : string.Empty;
        foreach (Block child in list)
        {
            if (child is not ListItemBlock item)
            {
                continue;
            }

            string bulletText = list.IsOrdered ? $"{indent}{ordinal++}. " : $"{indent}• ";
            ParseListItem(item, bulletText, inlines, blocks, blockquoteDepth, listDepth);
        }
    }

    private void ParseListItem(
        ListItemBlock item,
        string bulletText,
        InlineSpanCollector inlines,
        List<MarkdownBlock> blocks,
        int blockquoteDepth,
        int listDepth)
    {
        bool firstBlock = true;
        foreach (Block itemBlock in item)
        {
            switch (itemBlock)
            {
                case ParagraphBlock para when firstBlock:
                    _owner.AppendParagraph(para, inlines, blocks, blockquoteDepth, [new StyledSpan(bulletText, MarkdownStyles.ListMarker)], bulletText.Length);
                    break;
                case ParagraphBlock extraPara:
                    MarkdownParser.EnsureBlockSpacing(blocks, blockquoteDepth, extraPara.Span.Start);
                    _owner.AppendParagraph(extraPara, inlines, blocks, blockquoteDepth, [new StyledSpan(new string(' ', bulletText.Length), TextStyle.Default)], bulletText.Length);
                    break;
                case ListBlock nestedList:
                    Parse(nestedList, inlines, blocks, blockquoteDepth, listDepth + 1);
                    break;
                case FencedCodeBlock fenced:
                    MarkdownParser.EnsureBlockSpacing(blocks, blockquoteDepth, fenced.Span.Start);
                    _owner.AppendCodeBlock(fenced, fenced.Info ?? string.Empty, blocks, blockquoteDepth);
                    break;
                case QuoteBlock quote:
                    MarkdownParser.EnsureBlockSpacing(blocks, blockquoteDepth, quote.Span.Start);
                    _owner.ParseContainer(quote, inlines, blocks, blockquoteDepth + 1, listDepth + 1);
                    break;
                case ContainerBlock otherContainer:
                    _owner.ParseContainer(otherContainer, inlines, blocks, blockquoteDepth, listDepth + 1);
                    break;
            }

            firstBlock = false;
        }
    }
}
