using EscMark.Markdown.Abstractions.Parsing;

namespace EscMark.Markdown.Layout.Tables;

/// <summary>
/// Computes intrinsic water-filling column widths for rendered box-drawing tables.
/// </summary>
internal sealed class TableColumnBudget
{
    internal const int MinimumColumnWidth = 3;
    internal const int CellPadding = 2;
    private const int MaxMinimumColumnWidth = 22;

    internal int[] ColumnWidths { get; }

    private TableColumnBudget(int[] columnWidths)
    {
        ColumnWidths = columnWidths;
    }

    internal static TableColumnBudget Compute(IReadOnlyList<TableRow> rows, int columnCount, int effectiveTableWidth)
    {
        Span<int> maxWidths = columnCount <= 32 ? stackalloc int[columnCount] : new int[columnCount];
        Span<int> minWidths = columnCount <= 32 ? stackalloc int[columnCount] : new int[columnCount];
        maxWidths.Fill(MinimumColumnWidth);
        minWidths.Fill(MinimumColumnWidth);

        MeasureBounds(rows, minWidths, maxWidths);

        for (int c = 0; c < columnCount; c++)
        {
            minWidths[c] = Math.Min(minWidths[c], Math.Min(maxWidths[c], MaxMinimumColumnWidth));
        }

        int borderOverhead = (columnCount * CellPadding) + columnCount + 1;
        int availableContent = Math.Max(columnCount * MinimumColumnWidth, effectiveTableWidth - borderOverhead);
        int[] widths = AllocateWidths(minWidths, maxWidths, availableContent);
        return new TableColumnBudget(widths);
    }

    private static void MeasureBounds(IReadOnlyList<TableRow> rows, Span<int> minWidths, Span<int> maxWidths)
    {
        for (int r = 0; r < rows.Count; r++)
        {
            IReadOnlyList<TableCell> cells = rows[r].Cells;
            for (int c = 0; c < cells.Count; c++)
            {
                ReadOnlySpan<StyledSpan> spans = cells[c].Spans.Span;
                int width = SpanWordWrapper.Measure(spans);
                if (width > maxWidths[c])
                {
                    maxWidths[c] = width;
                }

                int longestWord = MeasureLongestWord(spans);
                if (longestWord > minWidths[c])
                {
                    minWidths[c] = longestWord;
                }
            }
        }
    }

    private static int[] AllocateWidths(ReadOnlySpan<int> minWidths, ReadOnlySpan<int> maxWidths, int availableContent)
    {
        int n = maxWidths.Length;
        int totalMax = Sum(maxWidths);
        if (totalMax <= availableContent)
        {
            return maxWidths.ToArray();
        }

        int totalMin = Sum(minWidths);
        if (totalMin >= availableContent)
        {
            return ScaleDownProportionally(minWidths, availableContent, totalMin);
        }

        int[] widths = minWidths.ToArray();
        Span<bool> locked = n <= 32 ? stackalloc bool[n] : new bool[n];
        locked.Clear();
        int remaining = LockFittingColumns(widths, maxWidths, locked, availableContent - totalMin);
        DistributeRemainingSqrt(widths, maxWidths, locked, remaining);
        return widths;
    }

    private static int[] ScaleDownProportionally(ReadOnlySpan<int> minWidths, int availableContent, int totalMin)
    {
        int[] widths = new int[minWidths.Length];
        for (int i = 0; i < minWidths.Length; i++)
        {
            widths[i] = Math.Max(MinimumColumnWidth, (minWidths[i] * availableContent) / Math.Max(1, totalMin));
        }

        return widths;
    }

    private static int LockFittingColumns(int[] widths, ReadOnlySpan<int> maxWidths, Span<bool> locked, int remainingBudget)
    {
        int n = widths.Length;
        bool changed = true;
        while (changed && remainingBudget > 0)
        {
            changed = false;
            int unlockedCount = CountAndLockSatisfied(widths, maxWidths, locked);
            if (unlockedCount == 0)
            {
                break;
            }

            int fairShareAdd = Math.Max(1, remainingBudget / unlockedCount);
            for (int i = 0; i < n; i++)
            {
                if (locked[i])
                {
                    continue;
                }

                int needed = maxWidths[i] - widths[i];
                if (needed <= fairShareAdd && needed <= remainingBudget)
                {
                    widths[i] = maxWidths[i];
                    remainingBudget -= needed;
                    locked[i] = true;
                    changed = true;
                }
            }
        }

        return remainingBudget;
    }

    private static int CountAndLockSatisfied(int[] widths, ReadOnlySpan<int> maxWidths, Span<bool> locked)
    {
        int unlockedCount = 0;
        for (int i = 0; i < widths.Length; i++)
        {
            if (locked[i])
            {
                continue;
            }

            if (widths[i] >= maxWidths[i])
            {
                locked[i] = true;
            }
            else
            {
                unlockedCount++;
            }
        }

        return unlockedCount;
    }

    private static void DistributeRemainingSqrt(int[] widths, ReadOnlySpan<int> maxWidths, Span<bool> locked, int remainingBudget)
    {
        if (remainingBudget <= 0)
        {
            return;
        }

        double totalWeight = 0;
        Span<double> weights = widths.Length <= 32 ? stackalloc double[widths.Length] : new double[widths.Length];
        weights.Clear();
        for (int i = 0; i < widths.Length; i++)
        {
            if (!locked[i] && maxWidths[i] > widths[i])
            {
                weights[i] = Math.Sqrt(maxWidths[i] - widths[i]);
                totalWeight += weights[i];
            }
        }

        if (totalWeight <= 0)
        {
            return;
        }

        int distributed = 0;
        int? lastUnlocked = null;
        for (int i = 0; i < widths.Length; i++)
        {
            if (weights[i] > 0)
            {
                int add = Math.Min(maxWidths[i] - widths[i], (int)Math.Floor((remainingBudget * weights[i]) / totalWeight));
                widths[i] += add;
                distributed += add;
                lastUnlocked = i;
            }
        }

        int leftover = remainingBudget - distributed;
        if (leftover > 0 && lastUnlocked is { } idx)
        {
            widths[idx] += Math.Min(leftover, maxWidths[idx] - widths[idx]);
        }
    }

    private static int MeasureLongestWord(ReadOnlySpan<StyledSpan> spans)
    {
        int best = MinimumColumnWidth;
        int current = 0;
        for (int i = 0; i < spans.Length; i++)
        {
            ReadOnlySpan<char> text = spans[i].TextSpan;
            for (int j = 0; j < text.Length; j++)
            {
                if (char.IsWhiteSpace(text[j]))
                {
                    if (current > best)
                    {
                        best = current;
                    }

                    current = 0;
                }
                else
                {
                    current++;
                }
            }
        }

        return Math.Max(best, current);
    }

    internal static int Sum(ReadOnlySpan<int> values)
    {
        int total = 0;
        for (int i = 0; i < values.Length; i++)
        {
            total += values[i];
        }

        return total;
    }
}
