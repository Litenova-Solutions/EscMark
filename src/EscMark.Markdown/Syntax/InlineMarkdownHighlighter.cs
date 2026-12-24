using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Syntax;

/// <summary>
/// Highlights inline Markdown formatting (code spans, links, autolinks, emphasis, strikethrough, and table pipes).
/// </summary>
internal sealed class InlineMarkdownHighlighter
{
    internal void Highlight(ReadOnlySpan<char> text, TextStyle baseStyle, List<StyledSpan> spans)
    {
        int i = 0;
        int plainStart = 0;

        while (i < text.Length)
        {
            if (TryMatchInline(text, ref i, ref plainStart, baseStyle, spans))
            {
                continue;
            }

            i++;
        }

        Flush(text, plainStart, text.Length, baseStyle, spans);
    }

    private static bool TryMatchInline(
        ReadOnlySpan<char> text,
        ref int i,
        ref int plainStart,
        TextStyle baseStyle,
        List<StyledSpan> spans)
    {
        char ch = text[i];

        if (ch == '`' && TryMatchCodeSpan(text, ref i, ref plainStart, baseStyle, spans))
        {
            return true;
        }

        if ((ch == '[' || (ch == '!' && i + 1 < text.Length && text[i + 1] == '['))
            && TryMatchLinkOrImage(text, ref i, ref plainStart, baseStyle, spans))
        {
            return true;
        }

        if (ch == 'h' && TryMatchAutolink(text, ref i, ref plainStart, baseStyle, spans))
        {
            return true;
        }

        if (ch == '*' && i + 1 < text.Length && text[i + 1] == '*'
            && TryMatchDelimited(text, "**", MarkdownStyles.Bold, ref i, ref plainStart, baseStyle, spans))
        {
            return true;
        }

        if (ch == '~' && i + 1 < text.Length && text[i + 1] == '~'
            && TryMatchDelimited(text, "~~", MarkdownStyles.Strikethrough, ref i, ref plainStart, baseStyle, spans))
        {
            return true;
        }

        if (ch == '*' && (i + 1 >= text.Length || text[i + 1] != '*')
            && TryMatchItalic(text, ref i, ref plainStart, baseStyle, spans))
        {
            return true;
        }

        if (ch == '|')
        {
            Flush(text, plainStart, i, baseStyle, spans);
            spans.Add(new StyledSpan("|", MarkdownStyles.TablePipe));
            i++;
            plainStart = i;
            return true;
        }

        return false;
    }

    private static bool TryMatchCodeSpan(ReadOnlySpan<char> text, ref int i, ref int plainStart, TextStyle baseStyle, List<StyledSpan> spans)
    {
        int close = text[(i + 1)..].IndexOf('`');
        if (close < 0)
        {
            return false;
        }

        Flush(text, plainStart, i, baseStyle, spans);
        spans.Add(new StyledSpan("`", MarkdownStyles.Marker));
        if (close > 0)
        {
            spans.Add(new StyledSpan(text.Slice(i + 1, close).ToString(), MarkdownStyles.InlineCode));
        }

        spans.Add(new StyledSpan("`", MarkdownStyles.Marker));
        i += close + 2;
        plainStart = i;
        return true;
    }

    private static bool TryMatchLinkOrImage(ReadOnlySpan<char> text, ref int i, ref int plainStart, TextStyle baseStyle, List<StyledSpan> spans)
    {
        int bracketStart = text[i] == '!' ? i + 1 : i;
        int closeBracket = text[(bracketStart + 1)..].IndexOf(']');
        if (closeBracket < 0)
        {
            return false;
        }

        int afterBracket = bracketStart + 1 + closeBracket + 1;
        if (afterBracket >= text.Length || text[afterBracket] != '(')
        {
            return false;
        }

        int closeParen = text[(afterBracket + 1)..].IndexOf(')');
        if (closeParen < 0)
        {
            return false;
        }

        Flush(text, plainStart, i, baseStyle, spans);
        spans.Add(new StyledSpan(text[i..(bracketStart + 1)].ToString(), MarkdownStyles.Marker));
        if (closeBracket > 0)
        {
            spans.Add(new StyledSpan(text.Slice(bracketStart + 1, closeBracket).ToString(), MarkdownStyles.LinkLabel));
        }

        spans.Add(new StyledSpan("](", MarkdownStyles.Marker));
        if (closeParen > 0)
        {
            spans.Add(new StyledSpan(text.Slice(afterBracket + 1, closeParen).ToString(), MarkdownStyles.LinkUrl));
        }

        spans.Add(new StyledSpan(")", MarkdownStyles.Marker));
        i = afterBracket + 1 + closeParen + 1;
        plainStart = i;
        return true;
    }

    private static bool TryMatchAutolink(ReadOnlySpan<char> text, ref int i, ref int plainStart, TextStyle baseStyle, List<StyledSpan> spans)
    {
        if (!text[i..].StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            && !text[i..].StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        int end = i;
        while (end < text.Length && !char.IsWhiteSpace(text[end]) && text[end] is not (')' or '>' or '"' or '\''))
        {
            end++;
        }

        Flush(text, plainStart, i, baseStyle, spans);
        spans.Add(new StyledSpan(text[i..end].ToString(), MarkdownStyles.LinkUrl));
        i = end;
        plainStart = i;
        return true;
    }

    private static bool TryMatchDelimited(
        ReadOnlySpan<char> text,
        string marker,
        TextStyle style,
        ref int i,
        ref int plainStart,
        TextStyle baseStyle,
        List<StyledSpan> spans)
    {
        int close = text[(i + marker.Length)..].IndexOf(marker, StringComparison.Ordinal);
        if (close <= 0)
        {
            return false;
        }

        Flush(text, plainStart, i, baseStyle, spans);
        spans.Add(new StyledSpan(marker, MarkdownStyles.Marker));
        spans.Add(new StyledSpan(text.Slice(i + marker.Length, close).ToString(), style));
        spans.Add(new StyledSpan(marker, MarkdownStyles.Marker));
        i += close + (marker.Length * 2);
        plainStart = i;
        return true;
    }

    private static bool TryMatchItalic(ReadOnlySpan<char> text, ref int i, ref int plainStart, TextStyle baseStyle, List<StyledSpan> spans)
    {
        int close = text[(i + 1)..].IndexOf('*');
        if (close <= 0 || text[i + 1] == ' ')
        {
            return false;
        }

        Flush(text, plainStart, i, baseStyle, spans);
        spans.Add(new StyledSpan("*", MarkdownStyles.Marker));
        spans.Add(new StyledSpan(text.Slice(i + 1, close).ToString(), MarkdownStyles.Italic));
        spans.Add(new StyledSpan("*", MarkdownStyles.Marker));
        i += close + 2;
        plainStart = i;
        return true;
    }

    private static void Flush(ReadOnlySpan<char> text, int start, int end, TextStyle style, List<StyledSpan> spans)
    {
        if (end > start)
        {
            spans.Add(new StyledSpan(text[start..end].ToString(), style));
        }
    }
}
