using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Parsing.Extensions;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Styling;
using EscMark.Markdown.Tables;

namespace EscMark.Markdown.Parsing;

/// <summary>
/// Parses GitHub Flavored Markdown pipe tables directly from source slices without intermediate AST allocations.
/// </summary>
internal sealed class TableBlockParser
{
    internal static MarkdownBlock.Table Parse(
        string source,
        ReadOnlySpan<(int Start, int Length)> rowSlices,
        MarkdownInlineParser inlines,
        SpanSlabArena arena,
        int blockquoteDepth,
        int sourceOffset,
        int sourceLine)
    {
        List<TableAlignment> alignments = ParseAlignments(source.AsSpan(rowSlices[1].Start, rowSlices[1].Length));
        int columnCount = alignments.Count;

        int dataRowCount = rowSlices.Length - 1;
        TableRow[] rows = new TableRow[dataRowCount];
        rows[0] = new TableRow
        {
            Cells = ParseRowCells(source, rowSlices[0].Start, rowSlices[0].Length, columnCount, MarkdownStyles.TableHeader, inlines, arena),
        };

        for (int r = 2; r < rowSlices.Length; r++)
        {
            rows[r - 1] = new TableRow
            {
                Cells = ParseRowCells(source, rowSlices[r].Start, rowSlices[r].Length, columnCount, TextStyle.Default, inlines, arena),
            };
        }

        return new MarkdownBlock.Table
        {
            Rows = rows,
            Alignments = alignments,
            BlockquoteDepth = blockquoteDepth,
            SourceOffset = sourceOffset,
            SourceLine = sourceLine,
        };
    }

    private static List<TableAlignment> ParseAlignments(ReadOnlySpan<char> delimiterLine)
    {
        ReadOnlySpan<char> trimmed = delimiterLine.Trim();
        int start = trimmed.Length > 0 && trimmed[0] == '|' ? 1 : 0;
        int end = trimmed.Length;
        if (end > start && trimmed[end - 1] == '|')
        {
            end--;
        }

        List<TableAlignment> alignments = [];
        int i = start;
        while (i <= end)
        {
            int pipe = i < end ? trimmed[i..end].IndexOf('|') : -1;
            int cellEnd = pipe < 0 ? end : i + pipe;
            TableAlignment alignment = GfmTableSyntax.TryParseAlignment(trimmed[i..cellEnd], out GfmColumnAlignment parsed)
                ? parsed.Alignment
                : TableAlignment.Left;
            alignments.Add(alignment);

            if (pipe < 0)
            {
                break;
            }

            i = cellEnd + 1;
        }

        return alignments;
    }

    private static TableCell[] ParseRowCells(
        string source,
        int lineStart,
        int lineLength,
        int columnCount,
        TextStyle cellBase,
        MarkdownInlineParser inlines,
        SpanSlabArena arena)
    {
        ReadOnlySpan<char> raw = source.AsSpan(lineStart, lineLength);
        int trimStart = 0;
        int trimEnd = raw.Length;
        while (trimStart < trimEnd && char.IsWhiteSpace(raw[trimStart]))
        {
            trimStart++;
        }

        while (trimEnd > trimStart && char.IsWhiteSpace(raw[trimEnd - 1]))
        {
            trimEnd--;
        }

        if (trimStart < trimEnd && raw[trimStart] == '|')
        {
            trimStart++;
        }

        if (trimEnd > trimStart && raw[trimEnd - 1] == '|' && (trimEnd - 2 < trimStart || raw[trimEnd - 2] != '\\'))
        {
            trimEnd--;
        }

        TableCell[] cells = new TableCell[columnCount];
        int col = 0;
        int cellStart = trimStart;
        bool inCode = false;

        for (int i = trimStart; i < trimEnd; i++)
        {
            char ch = raw[i];
            if (ch == '`')
            {
                inCode = !inCode;
            }
            else if (ch == '\\' && i + 1 < trimEnd)
            {
                i++;
            }
            else if (ch == '|' && !inCode)
            {
                if (col < columnCount)
                {
                    cells[col] = ParseCell(source, lineStart + cellStart, i - cellStart, cellBase, inlines, arena);
                }

                col++;
                cellStart = i + 1;
            }
        }

        if (col < columnCount)
        {
            cells[col] = ParseCell(source, lineStart + cellStart, trimEnd - cellStart, cellBase, inlines, arena);
            col++;
        }

        while (col < columnCount)
        {
            cells[col++] = TableCell.Empty;
        }

        return cells;
    }

    private static TableCell ParseCell(
        string source,
        int start,
        int length,
        TextStyle cellBase,
        MarkdownInlineParser inlines,
        SpanSlabArena arena)
    {
        ReadOnlySpan<char> slice = source.AsSpan(start, length);
        int trimStart = 0;
        int trimEnd = slice.Length;
        while (trimStart < trimEnd && char.IsWhiteSpace(slice[trimStart]))
        {
            trimStart++;
        }

        while (trimEnd > trimStart && char.IsWhiteSpace(slice[trimEnd - 1]))
        {
            trimEnd--;
        }

        int trimmedLen = trimEnd - trimStart;
        if (trimmedLen <= 0)
        {
            return TableCell.Empty;
        }

        int absStart = start + trimStart;
        int mark = arena.Begin();
        List<InlineImageEntry>? inlineImages = null;
        ReadOnlySpan<char> trimmed = source.AsSpan(absStart, trimmedLen);
        if (trimmed.Contains("![", StringComparison.Ordinal) || trimmed.Contains("<img", StringComparison.OrdinalIgnoreCase))
        {
            inlineImages = [];
        }

        if (trimmed.Contains("\\|", StringComparison.Ordinal))
        {
            string unescaped = trimmed.ToString().Replace("\\|", "|", StringComparison.Ordinal);
            inlines.ParseMemory(unescaped.AsMemory(), sourceBaseOffset: -1, cellBase, linkTarget: null, arena, ref mark, inlineImages);
        }
        else
        {
            inlines.ParseSlice(absStart, trimmedLen, cellBase, linkTarget: null, arena, ref mark, inlineImages);
        }

        return new TableCell
        {
            Spans = arena.Commit(mark),
            InlineImages = inlineImages is { Count: > 0 } ? inlineImages : [],
        };
    }
}
