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
            if (line[i] == '{')
            {
                depth++;
            }
            else if (line[i] == '}')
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

    internal static void FlushStringSegment(ReadOnlySpan<char> line, int start, int end, List<StyledSpan> spans)
    {
        if (end > start)
        {
            spans.Add(new StyledSpan(line[start..end].ToString(), SyntaxPalette.String));
        }
    }
}
