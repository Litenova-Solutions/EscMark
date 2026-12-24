using System.Text;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Tables;

namespace EscMark.Markdown.Tables;

/// <summary>
/// Represents a parsed GFM pipe table with alignment-aware formatting behavior.
/// </summary>
internal sealed class GfmTable
{
    private const int MinimumColumnWidth = 3;

    private readonly string _leadingPrefix;
    private readonly List<string>[] _rows;
    private readonly GfmColumnAlignment[] _alignments;
    private readonly int[] _columnWidths;

    private GfmTable(
        string leadingPrefix,
        List<string>[] rows,
        GfmColumnAlignment[] alignments,
        int[] columnWidths)
    {
        _leadingPrefix = leadingPrefix;
        _rows = rows;
        _alignments = alignments;
        _columnWidths = columnWidths;
    }

    internal static GfmTable Parse(IReadOnlyList<string> lines, LineRange range)
    {
        string prefix = GfmTableSyntax.ExtractLeadingPrefix(lines[range.StartLine]);
        int rowCount = range.LineCount;
        List<string>[] parsedRows = new List<string>[rowCount];
        int colCount = 1;

        for (int r = 0; r < rowCount; r++)
        {
            ReadOnlySpan<char> raw = lines[range.StartLine + r].AsSpan();
            if (prefix.Length > 0 && raw.StartsWith(prefix.AsSpan(), StringComparison.Ordinal))
            {
                raw = raw[prefix.Length..];
            }

            parsedRows[r] = GfmTableSyntax.SplitRow(raw.Trim());
            if (parsedRows[r].Count > colCount)
            {
                colCount = parsedRows[r].Count;
            }
        }

        GfmColumnAlignment[] alignments = ParseAlignments(parsedRows[1], colCount);
        int[] widths = MeasureColumnWidths(parsedRows, colCount);
        return new GfmTable(prefix, parsedRows, alignments, widths);
    }

    internal List<string> Format()
    {
        List<string> result = new(_rows.Length);
        StringBuilder sb = new();

        for (int r = 0; r < _rows.Length; r++)
        {
            sb.Clear();
            sb.Append(_leadingPrefix);
            sb.Append('|');

            if (r == 1)
            {
                AppendDelimiterRow(sb);
            }
            else
            {
                AppendDataRow(sb, _rows[r]);
            }

            result.Add(sb.ToString());
        }

        return result;
    }

    private void AppendDelimiterRow(StringBuilder sb)
    {
        for (int c = 0; c < _columnWidths.Length; c++)
        {
            sb.Append(' ');
            int w = _columnWidths[c];
            GfmColumnAlignment align = _alignments[c];
            switch (align.Alignment)
            {
                case TableAlignment.Center:
                    sb.Append(':').Append('-', Math.Max(1, w - 2)).Append(':');
                    break;
                case TableAlignment.Right:
                    sb.Append('-', Math.Max(2, w - 1)).Append(':');
                    break;
                case TableAlignment.Left when align.ExplicitLeftColon:
                    sb.Append(':').Append('-', Math.Max(2, w - 1));
                    break;
                default:
                    sb.Append('-', w);
                    break;
            }

            sb.Append(" |");
        }
    }

    private void AppendDataRow(StringBuilder sb, List<string> cells)
    {
        for (int c = 0; c < _columnWidths.Length; c++)
        {
            string cell = c < cells.Count ? cells[c] : string.Empty;
            int pad = Math.Max(0, _columnWidths[c] - cell.Length);
            sb.Append(' ');

            switch (_alignments[c].Alignment)
            {
                case TableAlignment.Right:
                    sb.Append(' ', pad).Append(cell);
                    break;
                case TableAlignment.Center:
                    int leftPad = pad / 2;
                    sb.Append(' ', leftPad).Append(cell).Append(' ', pad - leftPad);
                    break;
                default:
                    sb.Append(cell).Append(' ', pad);
                    break;
            }

            sb.Append(" |");
        }
    }

    private static GfmColumnAlignment[] ParseAlignments(List<string> delimiterCells, int colCount)
    {
        GfmColumnAlignment[] alignments = new GfmColumnAlignment[colCount];
        for (int c = 0; c < colCount; c++)
        {
            if (c < delimiterCells.Count && GfmTableSyntax.TryParseAlignment(delimiterCells[c].AsSpan(), out GfmColumnAlignment align))
            {
                alignments[c] = align;
            }
            else
            {
                alignments[c] = new GfmColumnAlignment(TableAlignment.Left, ExplicitLeftColon: false);
            }
        }

        return alignments;
    }

    private static int[] MeasureColumnWidths(List<string>[] rows, int colCount)
    {
        int[] widths = new int[colCount];
        Array.Fill(widths, MinimumColumnWidth);
        for (int r = 0; r < rows.Length; r++)
        {
            if (r == 1)
            {
                continue;
            }

            for (int c = 0; c < rows[r].Count; c++)
            {
                if (rows[r][c].Length > widths[c])
                {
                    widths[c] = rows[r][c].Length;
                }
            }
        }

        return widths;
    }
}
