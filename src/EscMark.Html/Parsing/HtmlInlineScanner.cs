using EscMark.Html.Abstractions.Nodes;
using EscMark.Html.Abstractions.Scanning;
using EscMark.Html.Lexing;

namespace EscMark.Html.Parsing;

/// <summary>
/// Scans inline HTML comments, void tags, paired formatting tags, and fallback raw tags inside prose spans.
/// </summary>
internal sealed class HtmlInlineScanner : IHtmlInlineScanner
{
    private readonly HtmlTagLexer _lexer;
    private readonly HtmlAttributeReader _attributes;
    private readonly HtmlTagRegistry _registry;

    public HtmlInlineScanner(HtmlTagLexer lexer, HtmlAttributeReader attributes, HtmlTagRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(lexer);
        ArgumentNullException.ThrowIfNull(attributes);
        ArgumentNullException.ThrowIfNull(registry);
        _lexer = lexer;
        _attributes = attributes;
        _registry = registry;
    }

    public bool TryScanInline(ReadOnlySpan<char> buffer, int position, out HtmlInlineMatch match)
    {
        match = default;
        if (position < 0 || position >= buffer.Length || buffer[position] != '<')
        {
            return false;
        }

        int close = buffer[(position + 1)..].IndexOf('>');
        if (close <= 0)
        {
            return false;
        }

        int tagEnd = position + 1 + close + 1;
        ReadOnlySpan<char> inner = buffer.Slice(position + 1, close);

        if (inner.StartsWith("!--", StringComparison.Ordinal))
        {
            int commentClose = buffer[(position + 4)..].IndexOf("-->", StringComparison.Ordinal);
            int commentEnd = commentClose >= 0 ? position + 4 + commentClose + 3 : tagEnd;
            match = new HtmlInlineMatch(HtmlInlineMatchKind.Comment, HtmlTagKind.Unknown, position, 0, commentEnd, null);
            return true;
        }

        if (_lexer.TryReadTag(buffer, position, out HtmlTagToken token, out int afterTag))
        {
            if (token.Kind == HtmlTagTokenKind.SelfClosing && token.TagKind == HtmlTagKind.Br)
            {
                match = new HtmlInlineMatch(HtmlInlineMatchKind.VoidTag, HtmlTagKind.Br, position, 0, afterTag, null);
                return true;
            }

            if (token.Kind == HtmlTagTokenKind.SelfClosing && token.TagKind == HtmlTagKind.Img)
            {
                if (_attributes.TryGetAttribute(token.Attributes, "src", out string src)
                    && !string.IsNullOrWhiteSpace(src))
                {
                    _attributes.TryGetAttribute(token.Attributes, "alt", out string alt);
                    int? widthPx = null;
                    int? widthPercent = null;
                    if (_attributes.TryGetAttribute(token.Attributes, "width", out string rawWidth))
                    {
                        ParseWidth(rawWidth, out widthPx, out widthPercent);
                    }

                    int? heightPx = null;
                    if (_attributes.TryGetAttribute(token.Attributes, "height", out string rawHeight))
                    {
                        heightPx = ParsePixels(rawHeight);
                    }

                    HtmlInlineImageData image = new()
                    {
                        Source = src.Trim(),
                        AltText = alt,
                        WidthPx = widthPx,
                        HeightPx = heightPx,
                        WidthPercent = widthPercent,
                    };
                    match = new HtmlInlineMatch(HtmlInlineMatchKind.InlineImage, HtmlTagKind.Img, position, 0, afterTag, null, image);
                    return true;
                }
            }

            if (token.Kind == HtmlTagTokenKind.Open
                && _registry.IsInlineFormattedTag(token.TagKind)
                && _lexer.FindMatchingCloseTag(buffer, afterTag, token.Name, out int innerEnd, out int afterClose))
            {
                string? href = null;
                if (token.TagKind == HtmlTagKind.A)
                {
                    if (!_attributes.TryGetAttribute(token.Attributes, "href", out string parsedHref)
                        || string.IsNullOrWhiteSpace(parsedHref))
                    {
                        return TryMatchFallbackRawTag(inner, position, tagEnd, out match);
                    }

                    href = parsedHref.Trim();
                }

                match = new HtmlInlineMatch(
                    HtmlInlineMatchKind.PairedTag,
                    token.TagKind,
                    afterTag,
                    innerEnd - afterTag,
                    afterClose,
                    href);
                return true;
            }
        }

        return TryMatchFallbackRawTag(inner, position, tagEnd, out match);
    }

    private static bool TryMatchFallbackRawTag(ReadOnlySpan<char> inner, int position, int tagEnd, out HtmlInlineMatch match)
    {
        if ((char.IsAsciiLetter(inner[0]) && IsValidOpenTag(inner))
            || (inner[0] == '/' && inner.Length > 1 && char.IsAsciiLetter(inner[1]) && IsValidCloseTag(inner)))
        {
            match = new HtmlInlineMatch(HtmlInlineMatchKind.RawTag, HtmlTagKind.Unknown, position, 0, tagEnd, null);
            return true;
        }

        match = default;
        return false;
    }

    private static bool IsValidOpenTag(ReadOnlySpan<char> inner)
    {
        int i = 1;
        while (i < inner.Length && (char.IsAsciiLetterOrDigit(inner[i]) || inner[i] == '-'))
        {
            i++;
        }

        return i == inner.Length || inner[i] is ' ' or '\t' or '/';
    }

    private static bool IsValidCloseTag(ReadOnlySpan<char> inner)
    {
        int i = 2;
        while (i < inner.Length && (char.IsAsciiLetterOrDigit(inner[i]) || inner[i] == '-'))
        {
            i++;
        }

        while (i < inner.Length && char.IsWhiteSpace(inner[i]))
        {
            i++;
        }

        return i == inner.Length;
    }

    private static void ParseWidth(string rawValue, out int? widthPx, out int? widthPercent)
    {
        widthPx = null;
        widthPercent = null;
        ReadOnlySpan<char> span = rawValue.AsSpan().Trim();
        if (span.IsEmpty)
        {
            return;
        }

        if (span[^1] == '%')
        {
            if (int.TryParse(span[..^1].Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int pct)
                && pct > 0)
            {
                widthPercent = pct;
            }

            return;
        }

        widthPx = ParsePixels(span);
    }

    private static int? ParsePixels(ReadOnlySpan<char> span)
    {
        ReadOnlySpan<char> trimmed = span.Trim();
        if (trimmed.EndsWith("px", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[..^2].Trim();
        }

        if (int.TryParse(trimmed, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int px)
            && px > 0)
        {
            return px;
        }

        return null;
    }
}
