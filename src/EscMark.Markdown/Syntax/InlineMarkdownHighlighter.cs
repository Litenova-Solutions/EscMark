using System.Buffers;
using System.Runtime.CompilerServices;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Syntax;

/// <summary>
/// Highlights inline Markdown formatting (code spans, links, autolinks, emphasis, strikethrough, and table pipes)
/// directly into a <see cref="SpanSlabArena"/> using SIMD <see cref="SearchValues{T}"/> scanning.
/// </summary>
internal sealed class InlineMarkdownHighlighter
{
    private static readonly SearchValues<char> FastTriggers = SearchValues.Create("`[!*~|");
    private static readonly SearchValues<char> AutolinkTriggers = SearchValues.Create("`[!*~|hH");

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    internal void Highlight(ReadOnlyMemory<char> textMem, TextStyle baseStyle, SpanSlabArena arena, ref int mark)
    {
        ReadOnlySpan<char> text = textMem.Span;
        bool hasScheme = text.Contains("://", StringComparison.Ordinal);
        SearchValues<char> triggers = hasScheme ? AutolinkTriggers : FastTriggers;
        int i = 0;
        int plainStart = 0;

        while (i < text.Length)
        {
            int next = text[i..].IndexOfAny(triggers);
            if (next < 0)
            {
                break;
            }

            i += next;
            if (TryMatchInline(textMem, text, ref i, ref plainStart, baseStyle, arena, ref mark))
            {
                continue;
            }

            i++;
        }

        Flush(textMem, plainStart, text.Length, baseStyle, arena, ref mark);
    }

    private static bool TryMatchInline(
        ReadOnlyMemory<char> textMem,
        ReadOnlySpan<char> text,
        ref int i,
        ref int plainStart,
        TextStyle baseStyle,
        SpanSlabArena arena,
        ref int mark)
    {
        char ch = text[i];

        if (ch == '`' && TryMatchCodeSpan(textMem, text, ref i, ref plainStart, baseStyle, arena, ref mark))
        {
            return true;
        }

        if ((ch == '[' || (ch == '!' && i + 1 < text.Length && text[i + 1] == '['))
            && TryMatchLinkOrImage(textMem, text, ref i, ref plainStart, baseStyle, arena, ref mark))
        {
            return true;
        }

        if (ch == 'h' && TryMatchAutolink(textMem, text, ref i, ref plainStart, baseStyle, arena, ref mark))
        {
            return true;
        }

        if (ch == '*' && i + 1 < text.Length && text[i + 1] == '*'
            && TryMatchDelimited(textMem, text, "**", MarkdownStyles.Bold, ref i, ref plainStart, baseStyle, arena, ref mark))
        {
            return true;
        }

        if (ch == '~' && i + 1 < text.Length && text[i + 1] == '~'
            && TryMatchDelimited(textMem, text, "~~", MarkdownStyles.Strikethrough, ref i, ref plainStart, baseStyle, arena, ref mark))
        {
            return true;
        }

        if (ch == '*' && (i + 1 >= text.Length || text[i + 1] != '*')
            && TryMatchItalic(textMem, text, ref i, ref plainStart, baseStyle, arena, ref mark))
        {
            return true;
        }

        if (ch == '|')
        {
            Flush(textMem, plainStart, i, baseStyle, arena, ref mark);
            arena.Add(new StyledSpan("|", MarkdownStyles.TablePipe), ref mark);
            i++;
            plainStart = i;
            return true;
        }

        return false;
    }

    private static bool TryMatchCodeSpan(
        ReadOnlyMemory<char> textMem,
        ReadOnlySpan<char> text,
        ref int i,
        ref int plainStart,
        TextStyle baseStyle,
        SpanSlabArena arena,
        ref int mark)
    {
        int close = text[(i + 1)..].IndexOf('`');
        if (close < 0)
        {
            return false;
        }

        Flush(textMem, plainStart, i, baseStyle, arena, ref mark);
        arena.Add(new StyledSpan("`", MarkdownStyles.Marker), ref mark);
        if (close > 0)
        {
            arena.Add(new StyledSpan(textMem.Slice(i + 1, close), MarkdownStyles.InlineCode), ref mark);
        }

        arena.Add(new StyledSpan("`", MarkdownStyles.Marker), ref mark);
        i += close + 2;
        plainStart = i;
        return true;
    }

    private static bool TryMatchLinkOrImage(
        ReadOnlyMemory<char> textMem,
        ReadOnlySpan<char> text,
        ref int i,
        ref int plainStart,
        TextStyle baseStyle,
        SpanSlabArena arena,
        ref int mark)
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

        Flush(textMem, plainStart, i, baseStyle, arena, ref mark);
        arena.Add(new StyledSpan(textMem.Slice(i, bracketStart + 1 - i), MarkdownStyles.Marker), ref mark);
        if (closeBracket > 0)
        {
            arena.Add(new StyledSpan(textMem.Slice(bracketStart + 1, closeBracket), MarkdownStyles.LinkLabel), ref mark);
        }

        arena.Add(new StyledSpan("](", MarkdownStyles.Marker), ref mark);
        if (closeParen > 0)
        {
            arena.Add(new StyledSpan(textMem.Slice(afterBracket + 1, closeParen), MarkdownStyles.LinkUrl), ref mark);
        }

        arena.Add(new StyledSpan(")", MarkdownStyles.Marker), ref mark);
        i = afterBracket + 1 + closeParen + 1;
        plainStart = i;
        return true;
    }

    private static bool TryMatchAutolink(
        ReadOnlyMemory<char> textMem,
        ReadOnlySpan<char> text,
        ref int i,
        ref int plainStart,
        TextStyle baseStyle,
        SpanSlabArena arena,
        ref int mark)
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

        Flush(textMem, plainStart, i, baseStyle, arena, ref mark);
        arena.Add(new StyledSpan(textMem.Slice(i, end - i), MarkdownStyles.LinkUrl), ref mark);
        i = end;
        plainStart = i;
        return true;
    }

    private static bool TryMatchDelimited(
        ReadOnlyMemory<char> textMem,
        ReadOnlySpan<char> text,
        string marker,
        TextStyle style,
        ref int i,
        ref int plainStart,
        TextStyle baseStyle,
        SpanSlabArena arena,
        ref int mark)
    {
        int close = text[(i + marker.Length)..].IndexOf(marker, StringComparison.Ordinal);
        if (close <= 0)
        {
            return false;
        }

        Flush(textMem, plainStart, i, baseStyle, arena, ref mark);
        arena.Add(new StyledSpan(marker, MarkdownStyles.Marker), ref mark);
        arena.Add(new StyledSpan(textMem.Slice(i + marker.Length, close), style), ref mark);
        arena.Add(new StyledSpan(marker, MarkdownStyles.Marker), ref mark);
        i += close + (marker.Length * 2);
        plainStart = i;
        return true;
    }

    private static bool TryMatchItalic(
        ReadOnlyMemory<char> textMem,
        ReadOnlySpan<char> text,
        ref int i,
        ref int plainStart,
        TextStyle baseStyle,
        SpanSlabArena arena,
        ref int mark)
    {
        int close = text[(i + 1)..].IndexOf('*');
        if (close <= 0 || text[i + 1] == ' ')
        {
            return false;
        }

        Flush(textMem, plainStart, i, baseStyle, arena, ref mark);
        arena.Add(new StyledSpan("*", MarkdownStyles.Marker), ref mark);
        arena.Add(new StyledSpan(textMem.Slice(i + 1, close), MarkdownStyles.Italic), ref mark);
        arena.Add(new StyledSpan("*", MarkdownStyles.Marker), ref mark);
        i += close + 2;
        plainStart = i;
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Flush(
        ReadOnlyMemory<char> textMem,
        int start,
        int end,
        TextStyle style,
        SpanSlabArena arena,
        ref int mark)
    {
        if (end > start)
        {
            arena.Add(new StyledSpan(textMem.Slice(start, end - start), style), ref mark);
        }
    }
}
