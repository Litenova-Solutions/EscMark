using EscMark.Html.Abstractions.Nodes;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Parsing.Html;

/// <summary>
/// Projects parsed HTML <c>&lt;table&gt;</c> elements into native <see cref="MarkdownBlock.Table"/> blocks.
/// </summary>
internal sealed class HtmlTableProjector
{
    private readonly HtmlAttributeLookup _attributes;

    public HtmlTableProjector(HtmlAttributeLookup attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        _attributes = attributes;
    }

    public MarkdownBlock.Table? ProjectTable(
        HtmlNode.Element table,
        int fragmentBaseOffset,
        int sourceOffset,
        int bqDepth,
        int? sourceLine,
        SpanSlabArena arena,
        HtmlBlockProjector projector)
    {
        List<TableRow> rows = [];
        List<TableAlignment> alignments = [];
        CollectRows(table.Children, fragmentBaseOffset, sourceOffset, arena, projector, rows, alignments);

        if (rows.Count == 0)
        {
            return null;
        }

        return new MarkdownBlock.Table
        {
            Rows = rows,
            Alignments = alignments,
            BlockquoteDepth = bqDepth,
            SourceOffset = sourceOffset,
            SourceLine = sourceLine,
        };
    }

    private void CollectRows(
        IReadOnlyList<HtmlNode> nodes,
        int fragmentBaseOffset,
        int tableSourceOffset,
        SpanSlabArena arena,
        HtmlBlockProjector projector,
        List<TableRow> rows,
        List<TableAlignment> alignments)
    {
        for (int i = 0; i < nodes.Count; i++)
        {
            if (nodes[i] is not HtmlNode.Element elem)
            {
                continue;
            }

            if (elem.TagKind is HtmlTagKind.Thead or HtmlTagKind.Tbody or HtmlTagKind.Tfoot)
            {
                CollectRows(elem.Children, fragmentBaseOffset, tableSourceOffset, arena, projector, rows, alignments);
                continue;
            }

            if (elem.TagKind != HtmlTagKind.Tr)
            {
                continue;
            }

            List<TableCell> cells = [];
            int colIdx = 0;
            for (int c = 0; c < elem.Children.Count; c++)
            {
                if (elem.Children[c] is not HtmlNode.Element cellElem)
                {
                    continue;
                }

                bool isTh = cellElem.TagKind == HtmlTagKind.Th;
                bool isTd = cellElem.TagKind == HtmlTagKind.Td;
                if (!isTh && !isTd)
                {
                    continue;
                }

                TableAlignment align = _attributes.ParseTableAlignment(cellElem.Attributes);
                while (alignments.Count <= colIdx)
                {
                    alignments.Add(TableAlignment.Left);
                }

                if (align != TableAlignment.Left)
                {
                    alignments[colIdx] = align;
                }

                int mark = arena.Begin();
                bool hasContent = false;
                int firstOffset = tableSourceOffset;
                TextStyle cellStyle = isTh ? MarkdownStyles.TableHeader : MarkdownStyles.Plain;
                projector.AppendInlineNodes(cellElem.Children, fragmentBaseOffset, cellStyle, linkTarget: null, ref mark, ref hasContent, ref firstOffset);
                cells.Add(new TableCell { Spans = arena.Commit(mark) });
                colIdx++;
            }

            if (cells.Count > 0)
            {
                rows.Add(new TableRow { Cells = cells });
            }
        }
    }
}
