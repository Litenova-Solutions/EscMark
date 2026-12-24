using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Styling;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using MarkdigTableCell = Markdig.Extensions.Tables.TableCell;
using MarkdigTableRow = Markdig.Extensions.Tables.TableRow;
using ModelTableCell = EscMark.Markdown.Abstractions.Parsing.TableCell;
using ModelTableRow = EscMark.Markdown.Abstractions.Parsing.TableRow;

namespace EscMark.Markdown.Parsing;

/// <summary>
/// Parses Markdig pipe tables into <see cref="MarkdownBlock.Table"/> blocks using typed row and cell models.
/// </summary>
internal sealed class TableBlockParser
{
    internal static MarkdownBlock.Table Parse(Table table, InlineSpanCollector inlines, int blockquoteDepth)
    {
        List<TableAlignment> alignments = ParseAlignments(table);
        List<ModelTableRow> rows = [];

        foreach (Block rowBlock in table)
        {
            if (rowBlock is not MarkdigTableRow row)
            {
                continue;
            }

            TextStyle cellBase = row.IsHeader ? MarkdownStyles.TableHeader : TextStyle.Default;
            rows.Add(new ModelTableRow
            {
                Cells = ParseRowCells(row, cellBase, inlines),
            });
        }

        return new MarkdownBlock.Table
        {
            Rows = rows,
            Alignments = alignments,
            BlockquoteDepth = blockquoteDepth,
            SourceOffset = table.Span.Start,
            SourceLine = table.Line + 1,
        };
    }

    private static List<TableAlignment> ParseAlignments(Table table)
    {
        List<TableAlignment> alignments = new(table.ColumnDefinitions.Count);
        foreach (TableColumnDefinition def in table.ColumnDefinitions)
        {
            alignments.Add(def.Alignment switch
            {
                TableColumnAlign.Center => TableAlignment.Center,
                TableColumnAlign.Right => TableAlignment.Right,
                _ => TableAlignment.Left,
            });
        }

        return alignments;
    }

    private static List<ModelTableCell> ParseRowCells(MarkdigTableRow row, TextStyle cellBase, InlineSpanCollector inlines)
    {
        List<ModelTableCell> cells = [];
        foreach (Block cellBlock in row)
        {
            if (cellBlock is not MarkdigTableCell cell)
            {
                continue;
            }

            List<StyledSpan> cellSpans = [];
            foreach (Block inner in cell)
            {
                if (inner is ParagraphBlock paragraph)
                {
                    if (cellSpans.Count > 0)
                    {
                        cellSpans.Add(new StyledSpan(" ", cellBase));
                    }

                    inlines.Collect(paragraph.Inline, cellBase, linkTarget: null, cellSpans);
                }
            }

            cells.Add(new ModelTableCell { Spans = cellSpans });
        }

        return cells;
    }
}
