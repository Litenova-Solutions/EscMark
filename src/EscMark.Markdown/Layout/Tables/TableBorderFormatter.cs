using System.Runtime.CompilerServices;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Layout.Tables;

/// <summary>
/// Glyph descriptor for a horizontal box-drawing table border line.
/// </summary>
internal sealed class TableBorderStyle
{
    public static TableBorderStyle Top { get; } = new() { Left = '┌', Middle = '┬', Right = '┐', Fill = '─' };
    public static TableBorderStyle HeaderDivider { get; } = new() { Left = '╞', Middle = '╪', Right = '╡', Fill = '═' };
    public static TableBorderStyle RowDivider { get; } = new() { Left = '├', Middle = '┼', Right = '┤', Fill = '─' };
    public static TableBorderStyle Bottom { get; } = new() { Left = '└', Middle = '┴', Right = '┘', Fill = '─' };

    public required char Left { get; init; }
    public required char Middle { get; init; }
    public required char Right { get; init; }
    public required char Fill { get; init; }
}

/// <summary>
/// Formats horizontal box-drawing borders and padded column separators for flowed tables.
/// </summary>
internal sealed class TableBorderFormatter
{
    private readonly string[] _midSeparators = CreatePaddedSeparators(33, " │ ");
    private readonly string[] _endSeparators = CreatePaddedSeparators(33, " │");

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal string GetRightSeparator(int pad, bool isLastColumn, SpaceCache spaces)
    {
        if (pad <= 0)
        {
            return isLastColumn ? _endSeparators[0] : _midSeparators[0];
        }

        if (isLastColumn)
        {
            return pad < _endSeparators.Length ? _endSeparators[pad] : string.Concat(spaces.Get(pad), " │");
        }

        return pad < _midSeparators.Length ? _midSeparators[pad] : string.Concat(spaces.Get(pad), " │ ");
    }

    internal ReadOnlyMemory<StyledSpan> BuildBorderSpans(
        int[] columnWidths,
        TableBorderStyle border,
        SpanSlabArena arena)
    {
        int totalLength = TableColumnBudget.Sum(columnWidths) + (columnWidths.Length * (TableColumnBudget.CellPadding + 1)) + 1;
        string borderText = string.Create(totalLength, (columnWidths, border), static (dest, state) =>
        {
            int[] widths = state.columnWidths;
            TableBorderStyle style = state.border;
            int pos = 0;
            dest[pos++] = style.Left;
            for (int i = 0; i < widths.Length; i++)
            {
                int fillLen = widths[i] + TableColumnBudget.CellPadding;
                dest.Slice(pos, fillLen).Fill(style.Fill);
                pos += fillLen;
                if (i < widths.Length - 1)
                {
                    dest[pos++] = style.Middle;
                }
            }

            dest[pos] = style.Right;
        });

        return arena.Single(new StyledSpan(borderText, MarkdownStyles.Border));
    }

    private static string[] CreatePaddedSeparators(int count, string suffix)
    {
        string[] arr = new string[count];
        for (int i = 0; i < count; i++)
        {
            arr[i] = i == 0 ? suffix : string.Concat(new string(' ', i), suffix);
        }

        return arr;
    }
}
