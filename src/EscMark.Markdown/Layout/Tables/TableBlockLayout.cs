using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Parsing.Extensions;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Layout.Blocks;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Layout.Tables;

/// <summary>
/// Lays out <see cref="MarkdownBlock.Table"/> blocks directly into the layout arena using <see cref="TableColumnBudget"/> and <see cref="TableBorderFormatter"/>.
/// </summary>
internal sealed class TableBlockLayout : IBlockLayout
{
    private static readonly StyledSpan LeftBorderSpan = new("│ ", MarkdownStyles.Border);
    private readonly TableBorderFormatter _borders = new();

    public void LayoutBlock(MarkdownBlock block, LayoutContext context, List<StyledLine> output)
    {
        if (block is not MarkdownBlock.Table table || table.Rows.Count == 0)
        {
            return;
        }

        int columnCount = CountColumns(table.Rows);
        if (columnCount == 0)
        {
            return;
        }

        int bqCols = table.BlockquoteDepth * LayoutContext.BlockquoteIndentColumns;
        int effectiveWidth = Math.Max(16, context.MaxColumns - bqCols);
        TableColumnBudget budget = TableColumnBudget.Compute(table.Rows, columnCount, effectiveWidth);

        ReadOnlyMemory<StyledSpan> topBorder = _borders.BuildBorderSpans(budget.ColumnWidths, TableBorderStyle.Top, context.Arena);
        ReadOnlyMemory<StyledSpan>? headerDivider = table.Rows.Count > 1
            ? _borders.BuildBorderSpans(budget.ColumnWidths, TableBorderStyle.HeaderDivider, context.Arena)
            : null;
        ReadOnlyMemory<StyledSpan>? rowDivider = table.Rows.Count > 2
            ? _borders.BuildBorderSpans(budget.ColumnWidths, TableBorderStyle.RowDivider, context.Arena)
            : null;
        ReadOnlyMemory<StyledSpan> bottomBorder = _borders.BuildBorderSpans(budget.ColumnWidths, TableBorderStyle.Bottom, context.Arena);

        output.Add(context.BuildBoxLine(table.BlockquoteDepth, topBorder, table.SourceOffset, sourceLineNumber: null));

        List<ReadOnlyMemory<StyledSpan>> wrappedCellLines = new(columnCount * 2);
        int[] cellStarts = new int[columnCount];
        int[] cellCounts = new int[columnCount];

        for (int r = 0; r < table.Rows.Count; r++)
        {
            EmitTableRow(table, r, columnCount, budget.ColumnWidths, wrappedCellLines, cellStarts, cellCounts, context, output);
            if (r == 0 && headerDivider.HasValue)
            {
                output.Add(context.BuildBoxLine(table.BlockquoteDepth, headerDivider.Value, table.SourceOffset, sourceLineNumber: null));
            }
            else if (r > 0 && r < table.Rows.Count - 1 && rowDivider.HasValue)
            {
                output.Add(context.BuildBoxLine(table.BlockquoteDepth, rowDivider.Value, table.SourceOffset, sourceLineNumber: null));
            }
        }

        output.Add(context.BuildBoxLine(table.BlockquoteDepth, bottomBorder, table.SourceOffset, sourceLineNumber: null));
    }

    private void EmitTableRow(
        MarkdownBlock.Table table,
        int rowIndex,
        int columnCount,
        int[] columnWidths,
        List<ReadOnlyMemory<StyledSpan>> wrappedCellLines,
        int[] cellStarts,
        int[] cellCounts,
        LayoutContext context,
        List<StyledLine> output)
    {
        TableRow row = table.Rows[rowIndex];
        wrappedCellLines.Clear();
        int rowHeight = 1;

        for (int c = 0; c < columnCount; c++)
        {
            cellStarts[c] = wrappedCellLines.Count;
            ReadOnlyMemory<StyledSpan> cellSpans = c < row.Cells.Count ? row.Cells[c].Spans : ReadOnlyMemory<StyledSpan>.Empty;
            int linesForCell = context.Wrapper.WrapCell(cellSpans, columnWidths[c], context.Arena, wrappedCellLines);
            cellCounts[c] = linesForCell;
            if (linesForCell > rowHeight)
            {
                rowHeight = linesForCell;
            }
        }

        int startLineIdx = output.Count;
        for (int sub = 0; sub < rowHeight; sub++)
        {
            ReadOnlyMemory<StyledSpan> lineSpans = BuildSubRowSpans(
                table.BlockquoteDepth,
                wrappedCellLines,
                cellStarts,
                cellCounts,
                sub,
                columnCount,
                columnWidths,
                table.Alignments,
                context);
            int? rowSourceLine = sub == 0 && table.SourceLine is { } src
                ? src + (rowIndex == 0 ? 0 : rowIndex + 1)
                : null;
            output.Add(new StyledLine(lineSpans, table.SourceOffset, headingLevel: 0, sourceLineNumber: rowSourceLine));
        }

        // Collect inline image regions from cells in this row.
        List<InlineImageEntry>? rowImages = null;
        for (int c = 0; c < row.Cells.Count; c++)
        {
            IReadOnlyList<InlineImageEntry> cellImgs = row.Cells[c].InlineImages;
            if (cellImgs.Count > 0)
            {
                rowImages ??= [];
                rowImages.AddRange(cellImgs);
            }
        }

        if (rowImages is not null)
        {
            InlineImageRegionCollector.CollectFromRange(output, startLineIdx, rowImages, context);
        }
    }

    private ReadOnlyMemory<StyledSpan> BuildSubRowSpans(
        int blockquoteDepth,
        List<ReadOnlyMemory<StyledSpan>> wrappedCellLines,
        int[] cellStarts,
        int[] cellCounts,
        int subRow,
        int columnCount,
        int[] columnWidths,
        IReadOnlyList<TableAlignment> alignments,
        LayoutContext context)
    {
        SpanSlabArena arena = context.Arena;
        int mark = arena.Begin();
        if (blockquoteDepth > 0)
        {
            context.AppendBlockquoteBars(ref mark, blockquoteDepth);
        }

        arena.Add(in LeftBorderSpan, ref mark);

        for (int c = 0; c < columnCount; c++)
        {
            ReadOnlyMemory<StyledSpan> cellLine = subRow < cellCounts[c]
                ? wrappedCellLines[cellStarts[c] + subRow]
                : ReadOnlyMemory<StyledSpan>.Empty;
            int contentWidth = cellLine.IsEmpty ? 0 : SpanWordWrapper.Measure(cellLine.Span);
            int pad = Math.Max(0, columnWidths[c] - contentWidth);
            TableAlignment align = c < alignments.Count ? alignments[c] : TableAlignment.Left;

            int leftPad = align switch
            {
                TableAlignment.Center => pad / 2,
                TableAlignment.Right => pad,
                _ => 0,
            };
            int rightPad = pad - leftPad;

            if (leftPad > 0)
            {
                arena.Add(new StyledSpan(context.Spaces.Get(leftPad), MarkdownStyles.NonSelectablePadding), ref mark);
            }

            if (!cellLine.IsEmpty)
            {
                arena.AddRange(cellLine.Span, ref mark);
            }

            arena.Add(
                new StyledSpan(_borders.GetRightSeparator(rightPad, isLastColumn: c == columnCount - 1, context.Spaces), MarkdownStyles.Border),
                ref mark);
        }

        return arena.Commit(mark);
    }

    private static int CountColumns(IReadOnlyList<TableRow> rows)
    {
        int count = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].Cells.Count > count)
            {
                count = rows[i].Cells.Count;
            }
        }

        return count;
    }
}
