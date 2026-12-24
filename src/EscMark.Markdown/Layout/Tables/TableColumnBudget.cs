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
        int[] maxWidths = new int[columnCount];
        int[] minWidths = new int[columnCount];
        Array.Fill(maxWidths, MinimumColumnWidth);
        Array.Fill(minWidths, MinimumColumnWidth);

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

    private static void MeasureBounds(IReadOnlyList<TableRow> rows, int[] minWidths, int[] maxWidths)
    {
        foreach (TableRow row in rows)
        {
            for (int c = 0; c < row.Cells.Count; c++)
            {
                IReadOnlyList<StyledSpan> spans = row.Cells[c].Spans;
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

    private static int[] AllocateWidths(int[] minWidths, int[] maxWidths, int availableContent)
    {
        int n = maxWidths.Length;
        int totalMax = Sum(maxWidths);
        if (totalMax <= availableContent)
        {
            return [.. maxWidths];
        }

        int totalMin = Sum(minWidths);
        if (totalMin >= availableContent)
        {
            return ScaleDownProportionally(minWidths, availableContent, totalMin);
        }

        int[] widths = [.. minWidths];
        bool[] locked = new bool[n];
        int remaining = LockFittingColumns(widths, maxWidths, locked, availableContent - totalMin);
        DistributeRemainingSqrt(widths, maxWidths, locked, remaining);
        return widths;
    }

    private static int[] ScaleDownProportionally(int[] minWidths, int availableContent, int totalMin)
    {
        int[] widths = new int[minWidths.Length];
        for (int i = 0; i < minWidths.Length; i++)
        {
            widths[i] = Math.Max(MinimumColumnWidth, (minWidths[i] * availableContent) / Math.Max(1, totalMin));
        }

        return widths;
    }

    private static int LockFittingColumns(int[] widths, int[] maxWidths, bool[] locked, int remainingBudget)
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

    private static int CountAndLockSatisfied(int[] widths, int[] maxWidths, bool[] locked)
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

    private static void DistributeRemainingSqrt(int[] widths, int[] maxWidths, bool[] locked, int remainingBudget)
    {
        if (remainingBudget <= 0)
        {
            return;
        }

        double totalWeight = 0;
        double[] weights = new double[widths.Length];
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

    private static int MeasureLongestWord(IReadOnlyList<StyledSpan> spans)
    {
        int best = MinimumColumnWidth;
        int current = 0;
        for (int i = 0; i < spans.Count; i++)
        {
            string text = spans[i].Text;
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

    internal static int Sum(int[] values)
    {
        int total = 0;
        for (int i = 0; i < values.Length; i++)
        {
            total += values[i];
        }

        return total;
    }
}
