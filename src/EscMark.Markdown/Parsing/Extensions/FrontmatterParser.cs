using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Parsing.Extensions;

/// <summary>
/// Parses leading YAML frontmatter blocks delimited by <c>---</c> into a compact <see cref="MarkdownBlock.Table"/>.
/// </summary>
internal sealed class FrontmatterParser
{
    private const int MaxFrontmatterLines = 80;

    internal static bool TryParse(
        ReadOnlySpan<char> src,
        List<MarkdownBlockScanner.LineInfo> lines,
        SpanSlabArena arena,
        out MarkdownBlock.Table? table,
        out int nextLineIndex)
    {
        table = null;
        nextLineIndex = 0;

        if (lines.Count < 3)
        {
            return false;
        }

        ReadOnlySpan<char> firstLine = src.Slice(lines[0].Start, lines[0].Length).Trim();
        if (!firstLine.SequenceEqual("---"))
        {
            return false;
        }

        int limit = Math.Min(lines.Count, MaxFrontmatterLines + 1);
        int closeIdx = -1;
        List<(string Key, string Value)> pairs = [];

        for (int i = 1; i < limit; i++)
        {
            ReadOnlySpan<char> line = src.Slice(lines[i].Start, lines[i].Length).Trim();
            if (line.SequenceEqual("---") || line.SequenceEqual("..."))
            {
                closeIdx = i;
                break;
            }

            if (line.IsEmpty || line[0] == '#')
            {
                continue;
            }

            int colon = line.IndexOf(':');
            if (colon <= 0)
            {
                continue;
            }

            string key = line[..colon].Trim().ToString();
            string value = line[(colon + 1)..].Trim().ToString();
            if (key.Length > 0)
            {
                pairs.Add((key, value));
            }
        }

        if (closeIdx < 0 || pairs.Count == 0)
        {
            return false;
        }

        List<TableRow> rows;
        TableAlignment[] alignments;

        if (pairs.Count <= 5)
        {
            TableCell[] headers = new TableCell[pairs.Count];
            TableCell[] values = new TableCell[pairs.Count];
            alignments = new TableAlignment[pairs.Count];
            for (int i = 0; i < pairs.Count; i++)
            {
                headers[i] = new TableCell { Spans = arena.Single(new StyledSpan(pairs[i].Key, MarkdownStyles.TableHeader)) };
                values[i] = new TableCell { Spans = arena.Single(new StyledSpan(pairs[i].Value, MarkdownStyles.Plain)) };
                alignments[i] = TableAlignment.Left;
            }

            rows =
            [
                new TableRow { Cells = headers },
                new TableRow { Cells = values },
            ];
        }
        else
        {
            rows = new List<TableRow>(pairs.Count + 1)
            {
                new TableRow
                {
                    Cells =
                    [
                        new TableCell { Spans = arena.Single(new StyledSpan("Property", MarkdownStyles.TableHeader)) },
                        new TableCell { Spans = arena.Single(new StyledSpan("Value", MarkdownStyles.TableHeader)) },
                    ],
                },
            };
            for (int i = 0; i < pairs.Count; i++)
            {
                rows.Add(new TableRow
                {
                    Cells =
                    [
                        new TableCell { Spans = arena.Single(new StyledSpan(pairs[i].Key, MarkdownStyles.Bold)) },
                        new TableCell { Spans = arena.Single(new StyledSpan(pairs[i].Value, MarkdownStyles.Plain)) },
                    ],
                });
            }

            alignments = [TableAlignment.Left, TableAlignment.Left];
        }

        table = new MarkdownBlock.Table
        {
            Rows = rows,
            Alignments = alignments,
            BlockquoteDepth = 0,
            SourceOffset = lines[0].Start,
            SourceLine = 1,
        };
        nextLineIndex = closeIdx + 1;
        return true;
    }
}
