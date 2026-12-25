using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Syntax.Tokenizers;

/// <summary>
/// Shared brace-matched interpolation scanning helper for C# interpolated strings and ECMAScript template literals.
/// </summary>
internal static class InterpolatedStringScanner
{
    internal static int FindMatchingBrace(ReadOnlySpan<char> line, int expressionStart)
    {
        int i = expressionStart;
        int depth = 1;
        while (i < line.Length && depth > 0)
        {
            int next = line[i..].IndexOfAny('{', '}');
            if (next < 0)
            {
                return line.Length;
            }

            i += next;
            if (line[i] == '{')
            {
                depth++;
            }
            else
            {
                depth--;
                if (depth == 0)
                {
                    return i;
                }
            }

            i++;
        }

        return i;
    }

    internal static void FlushStringSegment(
        ReadOnlyMemory<char> line,
        int start,
        int end,
        int sourceOffsetBase,
        SpanSlabArena arena,
        ref int mark)
    {
        int len = end - start;
        if (len > 0)
        {
            SourceRange? range = sourceOffsetBase >= 0 ? new SourceRange(sourceOffsetBase + start, len) : null;
            arena.Add(new StyledSpan(line.Slice(start, len), SyntaxPalette.String, null, range), ref mark);
        }
    }
}
