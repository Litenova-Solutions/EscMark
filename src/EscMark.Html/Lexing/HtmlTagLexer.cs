using EscMark.Html.Abstractions.Nodes;

namespace EscMark.Html.Lexing;

/// <summary>
/// Span-based HTML tag and comment lexer with balanced closing-tag lookup.
/// </summary>
internal sealed class HtmlTagLexer
{
    private readonly HtmlTagRegistry _registry;

    public HtmlTagLexer(HtmlTagRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        _registry = registry;
    }

    public bool TryReadTag(ReadOnlySpan<char> html, int position, out HtmlTagToken token, out int nextPosition)
    {
        token = default;
        nextPosition = position;
        if (position < 0 || position >= html.Length || html[position] != '<')
        {
            return false;
        }

        ReadOnlySpan<char> remaining = html[position..];
        if (remaining.StartsWith("<!--", StringComparison.Ordinal))
        {
            int closeComment = remaining[4..].IndexOf("-->", StringComparison.Ordinal);
            int end = closeComment >= 0 ? position + 4 + closeComment + 3 : html.Length;
            token = new HtmlTagToken
            {
                Kind = HtmlTagTokenKind.Comment,
                Name = ReadOnlySpan<char>.Empty,
                TagKind = HtmlTagKind.Unknown,
                Attributes = ReadOnlySpan<char>.Empty,
                Start = position,
                End = end,
            };
            nextPosition = end;
            return true;
        }

        int i = position + 1;
        if (i >= html.Length)
        {
            return false;
        }

        bool isClose = false;
        if (html[i] == '/')
        {
            isClose = true;
            i++;
        }

        if (i >= html.Length || !char.IsAsciiLetter(html[i]))
        {
            return false;
        }

        int nameStart = i;
        while (i < html.Length && (char.IsAsciiLetterOrDigit(html[i]) || html[i] == '-' || html[i] == ':'))
        {
            i++;
        }

        ReadOnlySpan<char> name = html.Slice(nameStart, i - nameStart);
        int attrStart = i;
        char quote = '\0';
        while (i < html.Length)
        {
            char c = html[i];
            if (quote != '\0')
            {
                if (c == quote)
                {
                    quote = '\0';
                }
            }
            else if (c is '"' or '\'')
            {
                quote = c;
            }
            else if (c == '>')
            {
                break;
            }

            i++;
        }

        if (i >= html.Length || html[i] != '>')
        {
            return false;
        }

        int attrEnd = i;
        bool selfClosing = false;
        if (!isClose && attrEnd > attrStart && html[attrEnd - 1] == '/')
        {
            selfClosing = true;
            attrEnd--;
        }

        if (!isClose && _registry.IsVoidTag(name))
        {
            selfClosing = true;
        }

        token = new HtmlTagToken
        {
            Kind = isClose
                ? HtmlTagTokenKind.Close
                : selfClosing ? HtmlTagTokenKind.SelfClosing : HtmlTagTokenKind.Open,
            Name = name,
            TagKind = _registry.Classify(name),
            Attributes = html.Slice(attrStart, Math.Max(0, attrEnd - attrStart)),
            Start = position,
            End = i + 1,
        };
        nextPosition = i + 1;
        return true;
    }

    public bool FindMatchingCloseTag(
        ReadOnlySpan<char> html,
        int searchStart,
        ReadOnlySpan<char> tagName,
        out int innerEnd,
        out int afterClosePosition)
    {
        innerEnd = html.Length;
        afterClosePosition = html.Length;
        int depth = 1;
        int i = searchStart;

        while (i < html.Length)
        {
            int rel = html[i..].IndexOf('<');
            if (rel < 0)
            {
                return false;
            }

            i += rel;
            if (!TryReadTag(html, i, out HtmlTagToken token, out int next))
            {
                i++;
                continue;
            }

            if (token.Name.Equals(tagName, StringComparison.OrdinalIgnoreCase))
            {
                if (token.Kind == HtmlTagTokenKind.Open)
                {
                    depth++;
                }
                else if (token.Kind == HtmlTagTokenKind.Close)
                {
                    depth--;
                    if (depth == 0)
                    {
                        innerEnd = token.Start;
                        afterClosePosition = next;
                        return true;
                    }
                }
            }

            i = next;
        }

        return false;
    }
}
