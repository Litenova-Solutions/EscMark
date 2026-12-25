using System.Globalization;
using System.Text;

namespace EscMark.Markdown.Parsing.Html;

/// <summary>
/// Zero-dependency span-based HTML tag and attribute scanner used for ahead-of-time Markdown HTML rendering.
/// </summary>
internal sealed class HtmlTagScanner
{
    internal enum TagKind : byte
    {
        Open,
        Close,
        SelfClosing,
        Comment,
    }

    internal readonly ref struct HtmlTagToken
    {
        public required TagKind Kind { get; init; }

        public required ReadOnlySpan<char> Name { get; init; }

        public required ReadOnlySpan<char> Attributes { get; init; }

        public required int Start { get; init; }

        public required int End { get; init; }
    }

    internal static bool TryReadTag(ReadOnlySpan<char> html, int pos, out HtmlTagToken token, out int nextPos)
    {
        token = default;
        nextPos = pos;
        if (pos < 0 || pos >= html.Length || html[pos] != '<')
        {
            return false;
        }

        ReadOnlySpan<char> rem = html[pos..];
        if (rem.StartsWith("<!--", StringComparison.Ordinal))
        {
            int closeComment = rem[4..].IndexOf("-->", StringComparison.Ordinal);
            int end = closeComment >= 0 ? pos + 4 + closeComment + 3 : html.Length;
            token = new HtmlTagToken
            {
                Kind = TagKind.Comment,
                Name = ReadOnlySpan<char>.Empty,
                Attributes = ReadOnlySpan<char>.Empty,
                Start = pos,
                End = end,
            };
            nextPos = end;
            return true;
        }

        int i = pos + 1;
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

        if (!isClose && IsVoidTag(name))
        {
            selfClosing = true;
        }

        token = new HtmlTagToken
        {
            Kind = isClose ? TagKind.Close : selfClosing ? TagKind.SelfClosing : TagKind.Open,
            Name = name,
            Attributes = html.Slice(attrStart, Math.Max(0, attrEnd - attrStart)),
            Start = pos,
            End = i + 1,
        };
        nextPos = i + 1;
        return true;
    }

    internal static bool FindMatchingCloseTag(
        ReadOnlySpan<char> html,
        int searchStart,
        ReadOnlySpan<char> tagName,
        out int innerEnd,
        out int afterClosePos)
    {
        innerEnd = html.Length;
        afterClosePos = html.Length;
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
            if (!TryReadTag(html, i, out HtmlTagToken tok, out int next))
            {
                i++;
                continue;
            }

            if (tok.Name.Equals(tagName, StringComparison.OrdinalIgnoreCase))
            {
                if (tok.Kind == TagKind.Open)
                {
                    depth++;
                }
                else if (tok.Kind == TagKind.Close)
                {
                    depth--;
                    if (depth == 0)
                    {
                        innerEnd = tok.Start;
                        afterClosePos = next;
                        return true;
                    }
                }
            }

            i = next;
        }

        return false;
    }

    internal static bool TryGetAttribute(ReadOnlySpan<char> attrs, string attributeName, out string value)
    {
        value = string.Empty;
        int i = 0;
        while (i < attrs.Length)
        {
            while (i < attrs.Length && char.IsWhiteSpace(attrs[i]))
            {
                i++;
            }

            if (i >= attrs.Length)
            {
                break;
            }

            int nameStart = i;
            while (i < attrs.Length && !char.IsWhiteSpace(attrs[i]) && attrs[i] != '=' && attrs[i] != '/')
            {
                i++;
            }

            ReadOnlySpan<char> name = attrs.Slice(nameStart, i - nameStart);
            while (i < attrs.Length && char.IsWhiteSpace(attrs[i]))
            {
                i++;
            }

            ReadOnlySpan<char> rawVal = ReadOnlySpan<char>.Empty;
            if (i < attrs.Length && attrs[i] == '=')
            {
                i++;
                while (i < attrs.Length && char.IsWhiteSpace(attrs[i]))
                {
                    i++;
                }

                if (i < attrs.Length && attrs[i] is '"' or '\'')
                {
                    char q = attrs[i++];
                    int valStart = i;
                    int relEnd = attrs[i..].IndexOf(q);
                    if (relEnd >= 0)
                    {
                        rawVal = attrs.Slice(valStart, relEnd);
                        i += relEnd + 1;
                    }
                    else
                    {
                        rawVal = attrs[valStart..];
                        i = attrs.Length;
                    }
                }
                else
                {
                    int valStart = i;
                    while (i < attrs.Length && !char.IsWhiteSpace(attrs[i]))
                    {
                        i++;
                    }

                    rawVal = attrs.Slice(valStart, i - valStart);
                }
            }

            if (name.Equals(attributeName.AsSpan(), StringComparison.OrdinalIgnoreCase))
            {
                value = DecodeEntities(rawVal);
                return true;
            }
        }

        return false;
    }

    internal static bool TryGetIntAttribute(ReadOnlySpan<char> attrs, string attributeName, out int result)
    {
        result = 0;
        if (!TryGetAttribute(attrs, attributeName, out string raw))
        {
            return false;
        }

        ReadOnlySpan<char> trimmed = raw.AsSpan().Trim();
        if (trimmed.EndsWith("px", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[..^2].Trim();
        }

        return int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out result) && result > 0;
    }

    internal static string DecodeEntities(ReadOnlySpan<char> text)
    {
        if (text.IndexOf('&') < 0)
        {
            return text.ToString();
        }

        var sb = new StringBuilder(text.Length);
        int i = 0;
        while (i < text.Length)
        {
            if (text[i] == '&' && HtmlEntityDecoder.TryDecode(text[i..], out int consumed, out string decoded))
            {
                sb.Append(decoded);
                i += consumed;
            }
            else
            {
                sb.Append(text[i++]);
            }
        }

        return sb.ToString();
    }

    internal static bool IsVoidTag(ReadOnlySpan<char> name)
        => name.Equals("br", StringComparison.OrdinalIgnoreCase)
            || name.Equals("hr", StringComparison.OrdinalIgnoreCase)
            || name.Equals("img", StringComparison.OrdinalIgnoreCase)
            || name.Equals("source", StringComparison.OrdinalIgnoreCase)
            || name.Equals("input", StringComparison.OrdinalIgnoreCase)
            || name.Equals("meta", StringComparison.OrdinalIgnoreCase)
            || name.Equals("link", StringComparison.OrdinalIgnoreCase)
            || name.Equals("wbr", StringComparison.OrdinalIgnoreCase);

    internal static bool IsMultiLineContainerTag(ReadOnlySpan<char> trimmedLine, out string tagName)
    {
        tagName = string.Empty;
        if (!TryReadTag(trimmedLine, 0, out HtmlTagToken tok, out _) || tok.Kind != TagKind.Open)
        {
            return false;
        }

        if (tok.Name.Equals("div", StringComparison.OrdinalIgnoreCase)
            || tok.Name.Equals("center", StringComparison.OrdinalIgnoreCase)
            || tok.Name.Equals("picture", StringComparison.OrdinalIgnoreCase)
            || tok.Name.Equals("table", StringComparison.OrdinalIgnoreCase)
            || tok.Name.Equals("figure", StringComparison.OrdinalIgnoreCase))
        {
            tagName = tok.Name.ToString();
            return true;
        }

        return false;
    }
}
