using System.Runtime.CompilerServices;
using System.Text;
using EscMark.Markdown.Abstractions.Layout;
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

    internal StyledLine BuildBorderLine(
        int blockquoteDepth,
        int[] columnWidths,
        TableBorderStyle border,
        int sourceOffset,
        LayoutContext context)
    {
        StringBuilder sb = new(TableColumnBudget.Sum(columnWidths) + (columnWidths.Length * 3) + 2);
        sb.Append(border.Left);
        for (int i = 0; i < columnWidths.Length; i++)
        {
            sb.Append(border.Fill, columnWidths[i] + TableColumnBudget.CellPadding);
            if (i < columnWidths.Length - 1)
            {
                sb.Append(border.Middle);
            }
        }

        sb.Append(border.Right);
        StyledSpan span = new(sb.ToString(), MarkdownStyles.Border);
        return context.BuildBoxLine(blockquoteDepth, [span], sourceOffset, sourceLineNumber: null);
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
