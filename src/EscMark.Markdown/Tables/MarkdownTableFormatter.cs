using EscMark.Markdown.Abstractions.Tables;

namespace EscMark.Markdown.Tables;

/// <summary>
/// Locates and formats GitHub Flavored Markdown pipe tables over plain line collections.
/// </summary>
internal sealed class MarkdownTableFormatter
{
    public IReadOnlyList<EditorTableRegion> FindTables(string sourceText)
    {
        ArgumentNullException.ThrowIfNull(sourceText);
        if (sourceText.Length == 0 || !sourceText.Contains('|'))
        {
            return [];
        }

        ReadOnlySpan<char> src = sourceText.AsSpan();
        List<Parsing.MarkdownBlockScanner.LineInfo> bounds = Parsing.MarkdownBlockScanner.SplitLineBounds(src);
        int count = bounds.Count;
        if (count < 2)
        {
            return [];
        }

        List<EditorTableRegion> regions = [];
        bool inCodeFence = false;
        char fenceMarker = '\0';
        int fenceLength = 0;
        int i = 0;

        while (i < count)
        {
            ReadOnlySpan<char> line = src.Slice(bounds[i].Start, bounds[i].Length);
            if (inCodeFence)
            {
                if (GfmTableSyntax.IsFenceClose(line, fenceMarker, fenceLength))
                {
                    inCodeFence = false;
                }

                i++;
                continue;
            }

            if (GfmTableSyntax.TryMatchFenceOpen(line, out char openMarker, out int openLength))
            {
                inCodeFence = true;
                fenceMarker = openMarker;
                fenceLength = openLength;
                i++;
                continue;
            }

            if (i + 1 < count
                && GfmTableSyntax.IsPotentialRow(line)
                && GfmTableSyntax.IsDelimiterRow(src.Slice(bounds[i + 1].Start, bounds[i + 1].Length)))
            {
                int end = i + 2;
                while (end < count)
                {
                    ReadOnlySpan<char> nextLine = src.Slice(bounds[end].Start, bounds[end].Length);
                    if (!GfmTableSyntax.IsPotentialRow(nextLine) || GfmTableSyntax.IsDelimiterRow(nextLine))
                    {
                        break;
                    }

                    end++;
                }

                LineRange range = new(i, end);
                string[] tableLines = new string[range.LineCount];
                for (int r = 0; r < tableLines.Length; r++)
                {
                    Parsing.MarkdownBlockScanner.LineInfo info = bounds[i + r];
                    tableLines[r] = sourceText.Substring(info.Start, info.Length);
                }

                bool needsFormatting = HasAnyDifference(
                    GfmTable.Parse(tableLines, new LineRange(0, tableLines.Length)).Format(),
                    tableLines,
                    0);

                regions.Add(new EditorTableRegion
                {
                    Id = new EditorTableId(regions.Count),
                    Lines = range,
                    HeaderLine = i,
                    DelimiterLine = i + 1,
                    NeedsFormatting = needsFormatting,
                });
                i = end;
                continue;
            }

            i++;
        }

        return regions;
    }

    public IReadOnlyList<EditorTableRegion> FindTables(IReadOnlyList<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (lines.Count < 2)
        {
            return [];
        }

        List<EditorTableRegion> regions = [];
        bool inCodeFence = false;
        char fenceMarker = '\0';
        int fenceLength = 0;
        int i = 0;

        while (i < lines.Count)
        {
            ReadOnlySpan<char> line = lines[i].AsSpan();
            if (inCodeFence)
            {
                if (GfmTableSyntax.IsFenceClose(line, fenceMarker, fenceLength))
                {
                    inCodeFence = false;
                }

                i++;
                continue;
            }

            if (GfmTableSyntax.TryMatchFenceOpen(line, out char openMarker, out int openLength))
            {
                inCodeFence = true;
                fenceMarker = openMarker;
                fenceLength = openLength;
                i++;
                continue;
            }

            if (IsTableStart(lines, i))
            {
                int end = FindTableEnd(lines, i);
                LineRange range = new(i, end);
                bool needsFormatting = HasAnyDifference(GfmTable.Parse(lines, range).Format(), lines, i);
                regions.Add(new EditorTableRegion
                {
                    Id = new EditorTableId(regions.Count),
                    Lines = range,
                    HeaderLine = i,
                    DelimiterLine = i + 1,
                    NeedsFormatting = needsFormatting,
                });
                i = end;
                continue;
            }

            i++;
        }

        return regions;
    }

    public TableFormatResult FormatLines(IReadOnlyList<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        IReadOnlyList<EditorTableRegion> tables = FindTables(lines);
        if (tables.Count == 0)
        {
            return TableFormatResult.Unchanged;
        }

        List<string> output = new(lines.Count);
        int cursor = 0;
        int tablesReformatted = 0;

        foreach (EditorTableRegion table in tables)
        {
            while (cursor < table.Lines.StartLine)
            {
                output.Add(lines[cursor++]);
            }

            List<string> formatted = GfmTable.Parse(lines, table.Lines).Format();
            if (HasAnyDifference(formatted, lines, table.Lines.StartLine))
            {
                tablesReformatted++;
            }

            output.AddRange(formatted);
            cursor = table.Lines.EndLine;
        }

        if (tablesReformatted == 0)
        {
            return TableFormatResult.Unchanged;
        }

        while (cursor < lines.Count)
        {
            output.Add(lines[cursor++]);
        }

        return new TableFormatResult
        {
            FormattedLines = output,
            TablesFormatted = tablesReformatted,
        };
    }

    public TableFormatResult FormatRange(IReadOnlyList<string> lines, LineRange range)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (range.LineCount < 2 || range.EndLine > lines.Count)
        {
            return TableFormatResult.Unchanged;
        }

        if (!IsTableStart(lines, range.StartLine))
        {
            return TableFormatResult.Unchanged;
        }

        List<string> formatted = GfmTable.Parse(lines, range).Format();
        if (!HasAnyDifference(formatted, lines, range.StartLine))
        {
            return TableFormatResult.Unchanged;
        }

        return new TableFormatResult
        {
            FormattedLines = formatted,
            TablesFormatted = 1,
        };
    }

    private static bool IsTableStart(IReadOnlyList<string> lines, int index)
        => index + 1 < lines.Count
           && GfmTableSyntax.IsPotentialRow(lines[index].AsSpan())
           && GfmTableSyntax.IsDelimiterRow(lines[index + 1].AsSpan());

    private static int FindTableEnd(IReadOnlyList<string> lines, int startIndex)
    {
        int end = startIndex + 2;
        while (end < lines.Count
               && GfmTableSyntax.IsPotentialRow(lines[end].AsSpan())
               && !GfmTableSyntax.IsDelimiterRow(lines[end].AsSpan()))
        {
            end++;
        }

        return end;
    }

    private static bool HasAnyDifference(List<string> formatted, IReadOnlyList<string> original, int startIndex)
    {
        for (int r = 0; r < formatted.Count; r++)
        {
            if (!string.Equals(formatted[r], original[startIndex + r], StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
