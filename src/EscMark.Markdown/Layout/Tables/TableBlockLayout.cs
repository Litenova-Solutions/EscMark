using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Layout.Tables;

/// <summary>
/// Lays out <see cref="MarkdownBlock.Table"/> blocks using <see cref="TableColumnBudget"/> and <see cref="TableBorderFormatter"/>.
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

        output.Add(_borders.BuildBorderLine(table.BlockquoteDepth, budget.ColumnWidths, TableBorderStyle.Top, table.SourceOffset, context));

        for (int r = 0; r < table.Rows.Count; r++)
        {
            EmitTableRow(table, r, columnCount, budget.ColumnWidths, context, output);
            EmitRowDivider(table, r, budget.ColumnWidths, context, output);
        }

        output.Add(_borders.BuildBorderLine(table.BlockquoteDepth, budget.ColumnWidths, TableBorderStyle.Bottom, table.SourceOffset, context));
    }

    private void EmitTableRow(
        MarkdownBlock.Table table,
        int rowIndex,
        int columnCount,
        int[] columnWidths,
        LayoutContext context,
        List<StyledLine> output)
    {
        TableRow row = table.Rows[rowIndex];
        List<List<StyledSpan>>[] wrappedCells = WrapRowCells(row, columnCount, columnWidths, context.Wrapper, out int rowHeight);

        for (int sub = 0; sub < rowHeight; sub++)
        {
            List<StyledSpan> lineSpans = BuildSubRowSpans(wrappedCells, sub, columnCount, columnWidths, table.Alignments, context.Spaces);
            int? rowSourceLine = sub == 0 && table.SourceLine is { } src
                ? src + (rowIndex == 0 ? 0 : rowIndex + 1)
                : null;
            output.Add(context.BuildBoxLine(table.BlockquoteDepth, lineSpans, table.SourceOffset, rowSourceLine));
        }
    }

    private void EmitRowDivider(
        MarkdownBlock.Table table,
        int rowIndex,
        int[] columnWidths,
        LayoutContext context,
        List<StyledLine> output)
    {
        if (rowIndex == 0 && table.Rows.Count > 1)
        {
            output.Add(_borders.BuildBorderLine(table.BlockquoteDepth, columnWidths, TableBorderStyle.HeaderDivider, table.SourceOffset, context));
        }
        else if (rowIndex > 0 && rowIndex < table.Rows.Count - 1)
        {
            output.Add(_borders.BuildBorderLine(table.BlockquoteDepth, columnWidths, TableBorderStyle.RowDivider, table.SourceOffset, context));
        }
    }

    private static List<List<StyledSpan>>[] WrapRowCells(
        TableRow row,
        int columnCount,
        int[] columnWidths,
        SpanWordWrapper wrapper,
        out int rowHeight)
    {
        List<List<StyledSpan>>[] wrapped = new List<List<StyledSpan>>[columnCount];
        rowHeight = 1;

        for (int c = 0; c < columnCount; c++)
        {
            IReadOnlyList<StyledSpan> cellSpans = c < row.Cells.Count ? row.Cells[c].Spans : [];
            wrapped[c] = wrapper.Wrap(cellSpans, columnWidths[c], columnWidths[c]);
            if (wrapped[c].Count > rowHeight)
            {
                rowHeight = wrapped[c].Count;
            }
        }

        return wrapped;
    }

    private List<StyledSpan> BuildSubRowSpans(
        List<List<StyledSpan>>[] wrappedCells,
        int subRow,
        int columnCount,
        int[] columnWidths,
        IReadOnlyList<TableAlignment> alignments,
        SpaceCache spaces)
    {
        List<StyledSpan> lineSpans = new((columnCount * 3) + 2) { LeftBorderSpan };

        for (int c = 0; c < columnCount; c++)
        {
            List<StyledSpan>? cellLine = subRow < wrappedCells[c].Count ? wrappedCells[c][subRow] : null;
            int contentWidth = cellLine is not null ? SpanWordWrapper.Measure(cellLine) : 0;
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
                lineSpans.Add(new StyledSpan(spaces.Get(leftPad), TextStyle.Default));
            }

            if (cellLine is not null)
            {
                lineSpans.AddRange(cellLine);
            }

            lineSpans.Add(new StyledSpan(_borders.GetRightSeparator(rightPad, isLastColumn: c == columnCount - 1, spaces), MarkdownStyles.Border));
        }

        return lineSpans;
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
