using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Syntax;

/// <summary>
/// Highlights block-level Markdown syntax prefixes (headings, rules, blockquotes, lists, task checkboxes, fences, and table delimiters)
/// directly into a <see cref="SpanSlabArena"/> without intermediate string or list allocations.
/// </summary>
internal sealed class BlockLineHighlighter
{
    private readonly InlineMarkdownHighlighter _inlines;

    public BlockLineHighlighter(InlineMarkdownHighlighter inlines)
    {
        ArgumentNullException.ThrowIfNull(inlines);
        _inlines = inlines;
    }

    internal ReadOnlyMemory<StyledSpan> HighlightFenceOpen(ReadOnlyMemory<char> lineMem, int markerLength, SpanSlabArena arena)
    {
        ReadOnlySpan<char> line = lineMem.Span;
        int start = 0;
        while (start < line.Length && char.IsWhiteSpace(line[start]))
        {
            start++;
        }

        int split = Math.Min(line.Length, start + markerLength);
        if (split >= line.Length)
        {
            return arena.Single(new StyledSpan(lineMem, MarkdownStyles.Fence));
        }

        int mark = arena.Begin();
        arena.Add(new StyledSpan(lineMem.Slice(0, split), MarkdownStyles.Fence), ref mark);
        arena.Add(new StyledSpan(lineMem.Slice(split), MarkdownStyles.FenceLanguage), ref mark);
        return arena.Commit(mark);
    }

    internal ReadOnlyMemory<StyledSpan> HighlightTableDelimiterRow(ReadOnlyMemory<char> lineMem, SpanSlabArena arena)
    {
        ReadOnlySpan<char> line = lineMem.Span;
        int mark = arena.Begin();
        int start = 0;
        for (int i = 0; i < line.Length; i++)
        {
            char ch = line[i];
            if (ch is '|' or ':')
            {
                if (i > start)
                {
                    arena.Add(new StyledSpan(lineMem.Slice(start, i - start), MarkdownStyles.TableDelimiter), ref mark);
                }

                arena.Add(new StyledSpan(ch == '|' ? "|" : ":", ch == '|' ? MarkdownStyles.TablePipe : MarkdownStyles.FenceLanguage), ref mark);
                start = i + 1;
            }
        }

        if (start < line.Length)
        {
            arena.Add(new StyledSpan(lineMem.Slice(start), MarkdownStyles.TableDelimiter), ref mark);
        }

        return arena.Commit(mark);
    }

    internal ReadOnlyMemory<StyledSpan> HighlightTableHeaderRow(ReadOnlyMemory<char> lineMem, SpanSlabArena arena)
    {
        int mark = arena.Begin();
        _inlines.Highlight(lineMem, MarkdownStyles.TableHeader, arena, ref mark);
        return arena.Commit(mark);
    }

    internal ReadOnlyMemory<StyledSpan> HighlightMarkdownLine(ReadOnlyMemory<char> lineMem, SpanSlabArena arena)
    {
        ReadOnlySpan<char> line = lineMem.Span;
        if (line.IsEmpty)
        {
            return ReadOnlyMemory<StyledSpan>.Empty;
        }

        int indent = 0;
        while (indent < line.Length && line[indent] == ' ')
        {
            indent++;
        }

        ReadOnlySpan<char> rest = line[indent..];
        if (rest.IsEmpty)
        {
            return arena.Single(new StyledSpan(lineMem, MarkdownStyles.Plain));
        }

        if (TryHighlightHeading(lineMem, line, indent, rest, arena, out ReadOnlyMemory<StyledSpan> headingSpans))
        {
            return headingSpans;
        }

        if (IsHorizontalRule(rest))
        {
            return arena.Single(new StyledSpan(lineMem, MarkdownStyles.Marker));
        }

        int mark = arena.Begin();
        int pos = 0;
        if (indent > 0)
        {
            arena.Add(new StyledSpan(lineMem.Slice(0, indent), MarkdownStyles.Plain), ref mark);
            pos = indent;
        }

        pos = ConsumeBlockquotes(lineMem, line, pos, arena, ref mark);
        pos = ConsumeListMarker(lineMem, line, pos, arena, ref mark);
        if (pos < line.Length)
        {
            _inlines.Highlight(lineMem.Slice(pos), MarkdownStyles.Plain, arena, ref mark);
        }

        return arena.Commit(mark);
    }

    private bool TryHighlightHeading(
        ReadOnlyMemory<char> lineMem,
        ReadOnlySpan<char> line,
        int indent,
        ReadOnlySpan<char> rest,
        SpanSlabArena arena,
        out ReadOnlyMemory<StyledSpan> spans)
    {
        if (rest[0] != '#')
        {
            spans = ReadOnlyMemory<StyledSpan>.Empty;
            return false;
        }

        int hashes = 0;
        while (hashes < rest.Length && hashes < 6 && rest[hashes] == '#')
        {
            hashes++;
        }

        if (hashes == 0 || (hashes < rest.Length && rest[hashes] != ' '))
        {
            spans = ReadOnlyMemory<StyledSpan>.Empty;
            return false;
        }

        TextStyle style = MarkdownStyles.ForHeadingLevel(hashes);
        int split = indent + hashes + (hashes < rest.Length ? 1 : 0);
        int mark = arena.Begin();
        arena.Add(new StyledSpan(lineMem.Slice(0, split), MarkdownStyles.Marker), ref mark);
        if (split < line.Length)
        {
            _inlines.Highlight(lineMem.Slice(split), style, arena, ref mark);
        }

        spans = arena.Commit(mark);
        return true;
    }

    private static int ConsumeBlockquotes(
        ReadOnlyMemory<char> lineMem,
        ReadOnlySpan<char> line,
        int pos,
        SpanSlabArena arena,
        ref int mark)
    {
        while (pos < line.Length && line[pos] == '>')
        {
            int start = pos++;
            if (pos < line.Length && line[pos] == ' ')
            {
                pos++;
            }

            arena.Add(new StyledSpan(lineMem.Slice(start, pos - start), MarkdownStyles.BlockquoteBar), ref mark);
            while (pos < line.Length && line[pos] == ' ')
            {
                pos++;
            }
        }

        return pos;
    }

    private static int ConsumeListMarker(
        ReadOnlyMemory<char> lineMem,
        ReadOnlySpan<char> line,
        int pos,
        SpanSlabArena arena,
        ref int mark)
    {
        if (pos + 1 < line.Length && line[pos] is '-' or '*' or '+' && line[pos + 1] == ' ')
        {
            arena.Add(new StyledSpan(lineMem.Slice(pos, 2), MarkdownStyles.ListMarker), ref mark);
            pos += 2;
            if (pos + 3 <= line.Length && line[pos] == '[' && line[pos + 2] == ']' && line[pos + 1] is ' ' or 'x' or 'X')
            {
                TextStyle boxStyle = line[pos + 1] is 'x' or 'X' ? MarkdownStyles.CheckedTask : MarkdownStyles.Marker;
                int boxEnd = pos + 3 < line.Length && line[pos + 3] == ' ' ? pos + 4 : pos + 3;
                arena.Add(new StyledSpan(lineMem.Slice(pos, boxEnd - pos), boxStyle), ref mark);
                pos = boxEnd;
            }

            return pos;
        }

        if (TryReadOrderedListMarker(line, pos, out int orderedEnd))
        {
            arena.Add(new StyledSpan(lineMem.Slice(pos, orderedEnd - pos), MarkdownStyles.ListMarker), ref mark);
            return orderedEnd;
        }

        return pos;
    }

    private static bool TryReadOrderedListMarker(ReadOnlySpan<char> span, int pos, out int end)
    {
        int i = pos;
        while (i < span.Length && char.IsAsciiDigit(span[i]))
        {
            i++;
        }

        if (i > pos && i + 1 < span.Length && span[i] is '.' or ')' && span[i + 1] == ' ')
        {
            end = i + 2;
            return true;
        }

        end = pos;
        return false;
    }

    private static bool IsHorizontalRule(ReadOnlySpan<char> trimmed)
    {
        if (trimmed.Length < 3 || trimmed[0] is not ('-' or '*' or '_'))
        {
            return false;
        }

        char marker = trimmed[0];
        int count = 0;
        for (int i = 0; i < trimmed.Length; i++)
        {
            if (trimmed[i] == marker)
            {
                count++;
            }
            else if (trimmed[i] != ' ')
            {
                return false;
            }
        }

        return count >= 3;
    }
}
