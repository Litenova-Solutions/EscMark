using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Syntax;

/// <summary>
/// Highlights block-level Markdown syntax prefixes (headings, rules, blockquotes, lists, task checkboxes, fences, and table delimiters).
/// </summary>
internal sealed class BlockLineHighlighter
{
    private readonly InlineMarkdownHighlighter _inlines;

    public BlockLineHighlighter(InlineMarkdownHighlighter inlines)
    {
        ArgumentNullException.ThrowIfNull(inlines);
        _inlines = inlines;
    }

    internal List<StyledSpan> HighlightFenceOpen(ReadOnlySpan<char> line, int markerLength)
    {
        int start = 0;
        while (start < line.Length && char.IsWhiteSpace(line[start]))
        {
            start++;
        }

        int split = Math.Min(line.Length, start + markerLength);
        if (split >= line.Length)
        {
            return [new StyledSpan(line.ToString(), MarkdownStyles.Fence)];
        }

        return
        [
            new StyledSpan(line[..split].ToString(), MarkdownStyles.Fence),
            new StyledSpan(line[split..].ToString(), MarkdownStyles.FenceLanguage),
        ];
    }

    internal List<StyledSpan> HighlightTableDelimiterRow(ReadOnlySpan<char> line)
    {
        List<StyledSpan> spans = [];
        int start = 0;
        for (int i = 0; i < line.Length; i++)
        {
            char ch = line[i];
            if (ch is '|' or ':')
            {
                if (i > start)
                {
                    spans.Add(new StyledSpan(line[start..i].ToString(), MarkdownStyles.TableDelimiter));
                }

                spans.Add(new StyledSpan(ch == '|' ? "|" : ":", ch == '|' ? MarkdownStyles.TablePipe : MarkdownStyles.FenceLanguage));
                start = i + 1;
            }
        }

        if (start < line.Length)
        {
            spans.Add(new StyledSpan(line[start..].ToString(), MarkdownStyles.TableDelimiter));
        }

        return spans;
    }

    internal List<StyledSpan> HighlightTableHeaderRow(ReadOnlySpan<char> line)
    {
        List<StyledSpan> spans = [];
        _inlines.Highlight(line, MarkdownStyles.TableHeader, spans);
        return spans;
    }

    internal List<StyledSpan> HighlightMarkdownLine(ReadOnlySpan<char> line)
    {
        if (line.IsEmpty)
        {
            return [];
        }

        int indent = 0;
        while (indent < line.Length && line[indent] == ' ')
        {
            indent++;
        }

        ReadOnlySpan<char> rest = line[indent..];
        if (rest.IsEmpty)
        {
            return [new StyledSpan(line.ToString(), MarkdownStyles.Plain)];
        }

        if (TryHighlightHeading(line, indent, rest, out List<StyledSpan> headingSpans))
        {
            return headingSpans;
        }

        if (IsHorizontalRule(rest))
        {
            return [new StyledSpan(line.ToString(), MarkdownStyles.Marker)];
        }

        List<StyledSpan> spans = [];
        int pos = 0;
        if (indent > 0)
        {
            spans.Add(new StyledSpan(line[..indent].ToString(), MarkdownStyles.Plain));
            pos = indent;
        }

        pos = ConsumeBlockquotes(line, pos, spans);
        pos = ConsumeListMarker(line, pos, spans);
        if (pos < line.Length)
        {
            _inlines.Highlight(line[pos..], MarkdownStyles.Plain, spans);
        }

        return spans;
    }

    private bool TryHighlightHeading(ReadOnlySpan<char> line, int indent, ReadOnlySpan<char> rest, out List<StyledSpan> spans)
    {
        spans = [];
        if (rest[0] != '#')
        {
            return false;
        }

        int hashes = 0;
        while (hashes < rest.Length && hashes < 6 && rest[hashes] == '#')
        {
            hashes++;
        }

        if (hashes == 0 || (hashes < rest.Length && rest[hashes] != ' '))
        {
            return false;
        }

        TextStyle style = MarkdownStyles.ForHeadingLevel(hashes);
        int split = indent + hashes + (hashes < rest.Length ? 1 : 0);
        spans.Add(new StyledSpan(line[..split].ToString(), MarkdownStyles.Marker));
        if (split < line.Length)
        {
            _inlines.Highlight(line[split..], style, spans);
        }

        return true;
    }

    private static int ConsumeBlockquotes(ReadOnlySpan<char> line, int pos, List<StyledSpan> spans)
    {
        while (pos < line.Length && line[pos] == '>')
        {
            int start = pos++;
            if (pos < line.Length && line[pos] == ' ')
            {
                pos++;
            }

            spans.Add(new StyledSpan(line[start..pos].ToString(), MarkdownStyles.BlockquoteBar));
            while (pos < line.Length && line[pos] == ' ')
            {
                pos++;
            }
        }

        return pos;
    }

    private static int ConsumeListMarker(ReadOnlySpan<char> line, int pos, List<StyledSpan> spans)
    {
        if (pos + 1 < line.Length && line[pos] is '-' or '*' or '+' && line[pos + 1] == ' ')
        {
            spans.Add(new StyledSpan(line[pos..(pos + 2)].ToString(), MarkdownStyles.ListMarker));
            pos += 2;
            if (pos + 3 <= line.Length && line[pos] == '[' && line[pos + 2] == ']' && line[pos + 1] is ' ' or 'x' or 'X')
            {
                TextStyle boxStyle = line[pos + 1] is 'x' or 'X' ? MarkdownStyles.CheckedTask : MarkdownStyles.Marker;
                int boxEnd = pos + 3 < line.Length && line[pos + 3] == ' ' ? pos + 4 : pos + 3;
                spans.Add(new StyledSpan(line[pos..boxEnd].ToString(), boxStyle));
                pos = boxEnd;
            }

            return pos;
        }

        if (TryReadOrderedListMarker(line, pos, out int orderedEnd))
        {
            spans.Add(new StyledSpan(line[pos..orderedEnd].ToString(), MarkdownStyles.ListMarker));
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
