using System.Buffers;
using System.Runtime.CompilerServices;
using System.Text;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Parsing.Html;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Parsing;

/// <summary>
/// Single-pass zero-allocation CommonMark and GFM inline parser using SIMD <see cref="SearchValues{T}"/> scanning.
/// </summary>
internal sealed class MarkdownInlineParser
{
    private static readonly SearchValues<char> InlineTriggersNoAutolink =
        SearchValues.Create("\\`*_~[!<&");

    private static readonly SearchValues<char> InlineTriggersWithAutolink =
        SearchValues.Create("\\`*_~[!<&hHwW");

    private static readonly SearchValues<char> AsciiPunctuation =
        SearchValues.Create("!\"#$%&'()*+,-./:;<=>?@[\\]^_`{|}~");

    private readonly string _source;
    private readonly ReadOnlyMemory<char> _sourceMem;
    private readonly DocumentLinkCollector _links;
    private readonly LinkReferenceMap _references;

    public MarkdownInlineParser(string source, DocumentLinkCollector links, LinkReferenceMap references)
    {
        _source = source;
        _sourceMem = source.AsMemory();
        _links = links;
        _references = references;
    }

    internal void RegisterLink(string displayText, string url)
        => _links.Add(displayText, url);

    /// <summary>
    /// Parses inline Markdown inside a contiguous slice of the source document directly into <paramref name="arena"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    internal void ParseSlice(
        int start,
        int length,
        TextStyle baseStyle,
        string? linkTarget,
        SpanSlabArena arena,
        ref int mark)
    {
        if (length <= 0)
        {
            return;
        }

        ParseRange(_sourceMem, _source.AsSpan(), start, start + length, sourceBaseOffset: 0, baseStyle, linkTarget, arena, ref mark);
    }

    /// <summary>
    /// Parses inline Markdown inside an arbitrary memory slice (for example, unescaped table cell text) into <paramref name="arena"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    internal void ParseMemory(
        ReadOnlyMemory<char> mem,
        int sourceBaseOffset,
        TextStyle baseStyle,
        string? linkTarget,
        SpanSlabArena arena,
        ref int mark)
    {
        if (mem.IsEmpty)
        {
            return;
        }

        ParseRange(mem, mem.Span, 0, mem.Length, sourceBaseOffset, baseStyle, linkTarget, arena, ref mark);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void ParseRange(
        ReadOnlyMemory<char> bufferMem,
        ReadOnlySpan<char> buffer,
        int start,
        int end,
        int sourceBaseOffset,
        TextStyle style,
        string? linkTarget,
        SpanSlabArena arena,
        ref int mark)
    {
        bool mayHaveBareAutolink = linkTarget is null
            && (buffer[start..end].Contains("://", StringComparison.Ordinal)
                || buffer[start..end].Contains("www.", StringComparison.OrdinalIgnoreCase));
        SearchValues<char> triggers = mayHaveBareAutolink ? InlineTriggersWithAutolink : InlineTriggersNoAutolink;
        int i = start;
        int plainStart = start;

        while (i < end)
        {
            int rel = buffer[i..end].IndexOfAny(triggers);
            if (rel < 0)
            {
                break;
            }

            i += rel;
            char ch = buffer[i];

            if (ch == '\\' && i + 1 < end && AsciiPunctuation.Contains(buffer[i + 1]))
            {
                FlushPlain(bufferMem, plainStart, i, sourceBaseOffset, style, linkTarget, arena, ref mark);
                EmitRange(bufferMem, i + 1, 1, sourceBaseOffset, style, linkTarget, arena, ref mark);
                i += 2;
                plainStart = i;
                continue;
            }

            if (ch == '`' && TryParseCodeSpan(bufferMem, buffer, i, end, sourceBaseOffset, style, linkTarget, arena, ref mark, ref plainStart, out int nextAfterCode))
            {
                i = nextAfterCode;
                continue;
            }

            if ((ch == '!' && i + 1 < end && buffer[i + 1] == '[')
                && TryParseImage(bufferMem, buffer, i, end, sourceBaseOffset, style, linkTarget, arena, ref mark, ref plainStart, out int nextAfterImage))
            {
                i = nextAfterImage;
                continue;
            }

            if (ch == '[' && linkTarget is null
                && TryParseLink(bufferMem, buffer, i, end, sourceBaseOffset, style, arena, ref mark, ref plainStart, out int nextAfterLink))
            {
                i = nextAfterLink;
                continue;
            }

            if ((ch is '*' or '_' or '~')
                && TryParseEmphasis(bufferMem, buffer, i, end, start, sourceBaseOffset, style, linkTarget, arena, ref mark, ref plainStart, out int nextAfterEmph))
            {
                i = nextAfterEmph;
                continue;
            }

            if (ch == '<' && TryParseAngleAutolinkOrHtml(bufferMem, buffer, i, end, sourceBaseOffset, style, linkTarget, arena, ref mark, ref plainStart, out int nextAfterAngle))
            {
                i = nextAfterAngle;
                continue;
            }

            if (ch == '&' && HtmlEntityDecoder.TryDecode(buffer[i..end], out int entityLen, out string decoded))
            {
                FlushPlain(bufferMem, plainStart, i, sourceBaseOffset, style, linkTarget, arena, ref mark);
                SourceRange? entitySrc = sourceBaseOffset >= 0 ? new SourceRange(sourceBaseOffset + i, entityLen) : null;
                arena.Add(new StyledSpan(decoded, style, linkTarget, entitySrc), ref mark);
                i += entityLen;
                plainStart = i;
                continue;
            }

            if (linkTarget is null && ch is 'h' or 'H' or 'w' or 'W'
                && TryParseBareAutolink(bufferMem, buffer, i, start, end, sourceBaseOffset, style, arena, ref mark, ref plainStart, out int nextAfterAuto))
            {
                i = nextAfterAuto;
                continue;
            }

            i++;
        }

        FlushPlain(bufferMem, plainStart, end, sourceBaseOffset, style, linkTarget, arena, ref mark);
    }

    private static bool TryParseCodeSpan(
        ReadOnlyMemory<char> bufferMem,
        ReadOnlySpan<char> buffer,
        int pos,
        int end,
        int sourceBaseOffset,
        TextStyle style,
        string? linkTarget,
        SpanSlabArena arena,
        ref int mark,
        ref int plainStart,
        out int nextPos)
    {
        nextPos = pos;
        int tickCount = 0;
        while (pos + tickCount < end && buffer[pos + tickCount] == '`')
        {
            tickCount++;
        }

        int search = pos + tickCount;
        int closePos = -1;
        while (search < end)
        {
            int rel = buffer[search..end].IndexOf('`');
            if (rel < 0)
            {
                break;
            }

            int candidate = search + rel;
            int run = 0;
            while (candidate + run < end && buffer[candidate + run] == '`')
            {
                run++;
            }

            if (run == tickCount)
            {
                closePos = candidate;
                break;
            }

            search = candidate + run;
        }

        if (closePos < 0)
        {
            nextPos = pos + tickCount;
            return false;
        }

        FlushPlain(bufferMem, plainStart, pos, sourceBaseOffset, style, linkTarget, arena, ref mark);

        int innerStart = pos + tickCount;
        int innerLen = closePos - innerStart;
        if (innerLen >= 2 && buffer[innerStart] == ' ' && buffer[closePos - 1] == ' ' && !buffer.Slice(innerStart, innerLen).IsWhiteSpace())
        {
            innerStart++;
            innerLen -= 2;
        }

        TextStyle codeStyle = MergeStyle(style, MarkdownStyles.InlineCode);
        SourceRange? src = sourceBaseOffset >= 0 ? new SourceRange(sourceBaseOffset + innerStart, innerLen) : null;
        arena.Add(new StyledSpan(bufferMem.Slice(innerStart, innerLen), codeStyle, linkTarget, src), ref mark);

        nextPos = closePos + tickCount;
        plainStart = nextPos;
        return true;
    }

    private bool TryParseEmphasis(
        ReadOnlyMemory<char> bufferMem,
        ReadOnlySpan<char> buffer,
        int pos,
        int end,
        int rangeStart,
        int sourceBaseOffset,
        TextStyle style,
        string? linkTarget,
        SpanSlabArena arena,
        ref int mark,
        ref int plainStart,
        out int nextPos)
    {
        nextPos = pos;
        char delim = buffer[pos];
        int run = 0;
        while (pos + run < end && buffer[pos + run] == delim)
        {
            run++;
        }

        if (delim == '~' && run > 2)
        {
            return false;
        }

        int openLen = delim == '~' ? run : (run >= 3 ? 3 : run);
        int contentStart = pos + openLen;
        if (contentStart >= end || char.IsWhiteSpace(buffer[contentStart]))
        {
            return false;
        }

        // CommonMark intraword underscore rule: word_word_word must not italicize.
        if (delim == '_' && pos > rangeStart && char.IsLetterOrDigit(buffer[pos - 1]))
        {
            return false;
        }

        int closePos = FindClosingDelimiter(buffer, contentStart, end, delim, openLen);
        if (closePos <= contentStart)
        {
            if (openLen == 3)
            {
                openLen = 2;
                contentStart = pos + 2;
                closePos = FindClosingDelimiter(buffer, contentStart, end, delim, 2);
            }

            if (closePos <= contentStart && openLen == 2 && delim != '~')
            {
                openLen = 1;
                contentStart = pos + 1;
                closePos = FindClosingDelimiter(buffer, contentStart, end, delim, 1);
            }

            if (closePos <= contentStart)
            {
                return false;
            }
        }

        FlushPlain(bufferMem, plainStart, pos, sourceBaseOffset, style, linkTarget, arena, ref mark);

        TextStyle innerStyle = delim switch
        {
            '~' => MergeStyle(style, MarkdownStyles.Strikethrough),
            _ when openLen == 3 => MergeStyle(MergeStyle(style, MarkdownStyles.Bold), MarkdownStyles.Italic),
            _ when openLen == 2 => MergeStyle(style, MarkdownStyles.Bold),
            _ => MergeStyle(style, MarkdownStyles.Italic),
        };

        ParseRange(bufferMem, buffer, contentStart, closePos, sourceBaseOffset, innerStyle, linkTarget, arena, ref mark);
        nextPos = closePos + openLen;
        plainStart = nextPos;
        return true;
    }

    private static int FindClosingDelimiter(ReadOnlySpan<char> buffer, int searchStart, int end, char delim, int openLen)
    {
        int i = searchStart;
        while (i < end)
        {
            char ch = buffer[i];
            if (ch == '\\' && i + 1 < end)
            {
                i += 2;
                continue;
            }

            if (ch == '`')
            {
                int ticks = 0;
                while (i + ticks < end && buffer[i + ticks] == '`')
                {
                    ticks++;
                }

                int s = i + ticks;
                bool matched = false;
                while (s < end)
                {
                    int rel = buffer[s..end].IndexOf('`');
                    if (rel < 0)
                    {
                        break;
                    }

                    int c = s + rel;
                    int r = 0;
                    while (c + r < end && buffer[c + r] == '`')
                    {
                        r++;
                    }

                    if (r == ticks)
                    {
                        i = c + r;
                        matched = true;
                        break;
                    }

                    s = c + r;
                }

                if (!matched)
                {
                    i += ticks;
                }

                continue;
            }

            if (ch == delim)
            {
                int run = 0;
                while (i + run < end && buffer[i + run] == delim)
                {
                    run++;
                }

                bool validClose = run >= openLen
                    && i > searchStart
                    && !char.IsWhiteSpace(buffer[i - 1])
                    && (delim != '_' || i + openLen >= end || !char.IsLetterOrDigit(buffer[i + openLen]));

                if (validClose)
                {
                    return i + (run - openLen);
                }

                i += run;
                continue;
            }

            i++;
        }

        return -1;
    }

    private bool TryParseLink(
        ReadOnlyMemory<char> bufferMem,
        ReadOnlySpan<char> buffer,
        int pos,
        int end,
        int sourceBaseOffset,
        TextStyle style,
        SpanSlabArena arena,
        ref int mark,
        ref int plainStart,
        out int nextPos)
    {
        nextPos = pos;
        int closeBracket = FindMatchingBracket(buffer, pos + 1, end);
        if (closeBracket < 0)
        {
            return false;
        }

        if (!TryResolveLinkTarget(buffer, pos + 1, closeBracket, end, out string url, out int linkEnd))
        {
            return false;
        }

        FlushPlain(bufferMem, plainStart, pos, sourceBaseOffset, style, linkTarget: null, arena, ref mark);

        string labelText = ExtractPlainLabel(buffer.Slice(pos + 1, closeBracket - (pos + 1)));
        _links.Add(labelText, url);

        TextStyle effectiveLink = MergeStyle(style, MarkdownStyles.LinkUrl);
        string? target = url.Length > 0 ? url : null;
        if (closeBracket > pos + 1)
        {
            ParseRange(bufferMem, buffer, pos + 1, closeBracket, sourceBaseOffset, effectiveLink, target, arena, ref mark);
        }
        else if (url.Length > 0)
        {
            SourceRange? src = sourceBaseOffset >= 0 ? new SourceRange(sourceBaseOffset + pos, linkEnd - pos) : null;
            arena.Add(new StyledSpan(url, effectiveLink, target, src), ref mark);
        }

        nextPos = linkEnd;
        plainStart = nextPos;
        return true;
    }

    private bool TryParseImage(
        ReadOnlyMemory<char> bufferMem,
        ReadOnlySpan<char> buffer,
        int pos,
        int end,
        int sourceBaseOffset,
        TextStyle style,
        string? linkTarget,
        SpanSlabArena arena,
        ref int mark,
        ref int plainStart,
        out int nextPos)
    {
        nextPos = pos;
        int closeBracket = FindMatchingBracket(buffer, pos + 2, end);
        if (closeBracket < 0)
        {
            return false;
        }

        if (!TryResolveLinkTarget(buffer, pos + 2, closeBracket, end, out string url, out int imgEnd))
        {
            return false;
        }

        FlushPlain(bufferMem, plainStart, pos, sourceBaseOffset, style, linkTarget, arena, ref mark);

        string label = ExtractPlainLabel(buffer.Slice(pos + 2, closeBracket - (pos + 2)));
        string alt = string.IsNullOrWhiteSpace(label) ? url : label;
        SourceRange? src = sourceBaseOffset >= 0 ? new SourceRange(sourceBaseOffset + pos, imgEnd - pos) : null;
        arena.Add(new StyledSpan($"[image: {alt}]", MarkdownStyles.ImageAlt, url.Length > 0 ? url : null, src), ref mark);

        nextPos = imgEnd;
        plainStart = nextPos;
        return true;
    }

    private bool TryResolveLinkTarget(
        ReadOnlySpan<char> buffer,
        int labelStart,
        int closeBracket,
        int end,
        out string url,
        out int totalEnd)
    {
        url = string.Empty;
        totalEnd = closeBracket + 1;
        int after = closeBracket + 1;

        if (after < end && buffer[after] == '(')
        {
            return TryParseInlineDestination(buffer, after, end, out url, out totalEnd);
        }

        if (!_references.IsEmpty)
        {
            if (after < end && buffer[after] == '[')
            {
                int refClose = buffer[(after + 1)..end].IndexOf(']');
                if (refClose >= 0)
                {
                    ReadOnlySpan<char> refLabel = refClose == 0
                        ? buffer.Slice(labelStart, closeBracket - labelStart)
                        : buffer.Slice(after + 1, refClose);
                    if (_references.TryGetUrl(refLabel, out url))
                    {
                        totalEnd = after + 1 + refClose + 1;
                        return true;
                    }
                }
            }
            else if (_references.TryGetUrl(buffer.Slice(labelStart, closeBracket - labelStart), out url))
            {
                totalEnd = after;
                return true;
            }
        }

        return false;
    }

    internal static bool TryParseInlineDestination(
        ReadOnlySpan<char> buffer,
        int openParen,
        int end,
        out string url,
        out int afterCloseParen)
    {
        url = string.Empty;
        afterCloseParen = openParen;

        int i = openParen + 1;
        while (i < end && char.IsWhiteSpace(buffer[i]))
        {
            i++;
        }

        if (i < end && buffer[i] == ')')
        {
            afterCloseParen = i + 1;
            return true;
        }

        int urlStart;
        int urlEnd;
        if (i < end && buffer[i] == '<')
        {
            urlStart = i + 1;
            int gt = buffer[urlStart..end].IndexOf('>');
            if (gt < 0)
            {
                return false;
            }

            urlEnd = urlStart + gt;
            i = urlEnd + 1;
        }
        else
        {
            urlStart = i;
            int parenDepth = 0;
            while (i < end)
            {
                char ch = buffer[i];
                if (ch == '\\' && i + 1 < end)
                {
                    i += 2;
                    continue;
                }

                if (ch == '(')
                {
                    parenDepth++;
                }
                else if (ch == ')')
                {
                    if (parenDepth == 0)
                    {
                        break;
                    }

                    parenDepth--;
                }
                else if (char.IsWhiteSpace(ch))
                {
                    break;
                }

                i++;
            }

            urlEnd = i;
        }

        while (i < end && char.IsWhiteSpace(buffer[i]))
        {
            i++;
        }

        // Optional link title: "...", '...', or (...)
        if (i < end && buffer[i] is '"' or '\'' or '(')
        {
            char closeTitle = buffer[i] == '(' ? ')' : buffer[i];
            i++;
            while (i < end && buffer[i] != closeTitle)
            {
                if (buffer[i] == '\\' && i + 1 < end)
                {
                    i += 2;
                    continue;
                }

                i++;
            }

            if (i >= end)
            {
                return false;
            }

            i++;
            while (i < end && char.IsWhiteSpace(buffer[i]))
            {
                i++;
            }
        }

        if (i >= end || buffer[i] != ')')
        {
            return false;
        }

        url = UnescapeUrl(buffer.Slice(urlStart, urlEnd - urlStart));
        afterCloseParen = i + 1;
        return true;
    }

    private bool TryParseAngleAutolinkOrHtml(
        ReadOnlyMemory<char> bufferMem,
        ReadOnlySpan<char> buffer,
        int pos,
        int end,
        int sourceBaseOffset,
        TextStyle style,
        string? linkTarget,
        SpanSlabArena arena,
        ref int mark,
        ref int plainStart,
        out int nextPos)
    {
        nextPos = pos;
        int close = buffer[(pos + 1)..end].IndexOf('>');
        if (close <= 0)
        {
            return false;
        }

        int tagEnd = pos + 1 + close + 1;
        ReadOnlySpan<char> inner = buffer.Slice(pos + 1, close);

        // Angle-bracket autolink: <https://...> or <http://...> or <mailto:...>
        if (linkTarget is null && !inner.Contains(' ') && !inner.Contains('<')
            && (inner.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                || inner.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                || inner.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)))
        {
            FlushPlain(bufferMem, plainStart, pos, sourceBaseOffset, style, linkTarget: null, arena, ref mark);
            string url = inner.ToString();
            _links.Add(url, url);
            SourceRange? src = sourceBaseOffset >= 0 ? new SourceRange(sourceBaseOffset + pos + 1, close) : null;
            arena.Add(new StyledSpan(bufferMem.Slice(pos + 1, close), MergeStyle(style, MarkdownStyles.LinkUrl), url, src), ref mark);
            nextPos = tagEnd;
            plainStart = nextPos;
            return true;
        }

        // Inline HTML comment: <!-- ... --> (hidden in rendered preview)
        if (inner.StartsWith("!--", StringComparison.Ordinal))
        {
            int commentClose = buffer[(pos + 4)..end].IndexOf("-->", StringComparison.Ordinal);
            int commentEnd = commentClose >= 0 ? pos + 4 + commentClose + 3 : tagEnd;
            FlushPlain(bufferMem, plainStart, pos, sourceBaseOffset, style, linkTarget, arena, ref mark);
            nextPos = commentEnd;
            plainStart = nextPos;
            return true;
        }

        // Inline HTML formatting tags (<kbd>, <strong>, <em>, <code>, <a href>, <br>, <del>, <u>, <mark>, <sup>, <sub>)
        if (HtmlTagScanner.TryReadTag(buffer[..end], pos, out HtmlTagScanner.HtmlTagToken tok, out int afterTag))
        {
            if (tok.Kind == HtmlTagScanner.TagKind.SelfClosing && tok.Name.Equals("br", StringComparison.OrdinalIgnoreCase))
            {
                FlushPlain(bufferMem, plainStart, pos, sourceBaseOffset, style, linkTarget, arena, ref mark);
                arena.Add(new StyledSpan(" ", style, linkTarget), ref mark);
                nextPos = afterTag;
                plainStart = nextPos;
                return true;
            }

            if (tok.Kind == HtmlTagScanner.TagKind.Open
                && TryMapInlineHtmlStyle(tok, style, linkTarget, out TextStyle innerStyle, out string? innerLink)
                && HtmlTagScanner.FindMatchingCloseTag(buffer[..end], afterTag, tok.Name, out int innerEnd, out int afterClose))
            {
                FlushPlain(bufferMem, plainStart, pos, sourceBaseOffset, style, linkTarget, arena, ref mark);
                if (innerLink is not null && innerLink != linkTarget)
                {
                    string display = HtmlTagScanner.DecodeEntities(buffer[afterTag..innerEnd]).Trim();
                    if (display.Length > 0)
                    {
                        _links.Add(display, innerLink);
                    }
                }

                ParseRange(bufferMem, buffer, afterTag, innerEnd, sourceBaseOffset, innerStyle, innerLink, arena, ref mark);
                nextPos = afterClose;
                plainStart = nextPos;
                return true;
            }
        }

        // Fallback for unrecognized inline HTML tags
        if ((char.IsAsciiLetter(inner[0]) && IsValidInlineHtmlTag(inner))
            || (inner[0] == '/' && inner.Length > 1 && char.IsAsciiLetter(inner[1]) && IsValidClosingHtmlTag(inner)))
        {
            FlushPlain(bufferMem, plainStart, pos, sourceBaseOffset, style, linkTarget, arena, ref mark);
            SourceRange? src = sourceBaseOffset >= 0 ? new SourceRange(sourceBaseOffset + pos, tagEnd - pos) : null;
            arena.Add(new StyledSpan(bufferMem.Slice(pos, tagEnd - pos), MarkdownStyles.RawHtml, linkTarget, src), ref mark);
            nextPos = tagEnd;
            plainStart = nextPos;
            return true;
        }

        return false;
    }

    private static bool TryMapInlineHtmlStyle(
        HtmlTagScanner.HtmlTagToken tok,
        TextStyle current,
        string? currentLink,
        out TextStyle mappedStyle,
        out string? mappedLink)
    {
        mappedStyle = current;
        mappedLink = currentLink;
        ReadOnlySpan<char> name = tok.Name;

        if (name.Equals("strong", StringComparison.OrdinalIgnoreCase) || name.Equals("b", StringComparison.OrdinalIgnoreCase))
        {
            mappedStyle = MergeStyle(current, MarkdownStyles.Bold);
            return true;
        }

        if (name.Equals("em", StringComparison.OrdinalIgnoreCase) || name.Equals("i", StringComparison.OrdinalIgnoreCase))
        {
            mappedStyle = MergeStyle(current, MarkdownStyles.Italic);
            return true;
        }

        if (name.Equals("code", StringComparison.OrdinalIgnoreCase))
        {
            mappedStyle = MergeStyle(current, MarkdownStyles.InlineCode);
            return true;
        }

        if (name.Equals("kbd", StringComparison.OrdinalIgnoreCase))
        {
            mappedStyle = MergeStyle(current, new TextStyle(ColorSlot.AccentCyan, ColorSlot.Surface, TextStyleFlags.Bold));
            return true;
        }

        if (name.Equals("del", StringComparison.OrdinalIgnoreCase) || name.Equals("s", StringComparison.OrdinalIgnoreCase))
        {
            mappedStyle = MergeStyle(current, MarkdownStyles.Strikethrough);
            return true;
        }

        if (name.Equals("u", StringComparison.OrdinalIgnoreCase) || name.Equals("ins", StringComparison.OrdinalIgnoreCase))
        {
            mappedStyle = current.WithFlags(current.Flags | TextStyleFlags.Underline);
            return true;
        }

        if (name.Equals("mark", StringComparison.OrdinalIgnoreCase))
        {
            mappedStyle = new TextStyle(ColorSlot.ForegroundBright, ColorSlot.AccentOrange);
            return true;
        }

        if (name.Equals("sub", StringComparison.OrdinalIgnoreCase) || name.Equals("sup", StringComparison.OrdinalIgnoreCase))
        {
            mappedStyle = current.WithForeground(ColorSlot.ForegroundSecondary);
            return true;
        }

        if (name.Equals("a", StringComparison.OrdinalIgnoreCase)
            && HtmlTagScanner.TryGetAttribute(tok.Attributes, "href", out string href)
            && !string.IsNullOrWhiteSpace(href))
        {
            mappedStyle = MergeStyle(current, MarkdownStyles.LinkUrl);
            mappedLink = href.Trim();
            return true;
        }

        return false;
    }

    private bool TryParseBareAutolink(
        ReadOnlyMemory<char> bufferMem,
        ReadOnlySpan<char> buffer,
        int pos,
        int rangeStart,
        int end,
        int sourceBaseOffset,
        TextStyle style,
        SpanSlabArena arena,
        ref int mark,
        ref int plainStart,
        out int nextPos)
    {
        nextPos = pos;
        if (pos > rangeStart && buffer[pos - 1] is not (' ' or '\t' or '(' or '[' or '*' or '_' or '~'))
        {
            return false;
        }

        ReadOnlySpan<char> rem = buffer[pos..end];
        bool isHttp = rem.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            || rem.StartsWith("http://", StringComparison.OrdinalIgnoreCase);
        bool isWww = !isHttp && rem.StartsWith("www.", StringComparison.OrdinalIgnoreCase);
        if (!isHttp && !isWww)
        {
            return false;
        }

        int urlEnd = pos;
        while (urlEnd < end && !char.IsWhiteSpace(buffer[urlEnd]) && buffer[urlEnd] is not ('<' or '>'))
        {
            urlEnd++;
        }

        // Trim trailing GFM punctuation.
        while (urlEnd > pos)
        {
            char last = buffer[urlEnd - 1];
            if (last is '?' or '!' or '.' or ',' or ':' or '*' or '_' or '~' or '\'' or '"')
            {
                urlEnd--;
                continue;
            }

            if (last == ')')
            {
                ReadOnlySpan<char> cand = buffer[pos..urlEnd];
                int opens = 0;
                int closes = 0;
                for (int k = 0; k < cand.Length; k++)
                {
                    if (cand[k] == '(') opens++;
                    else if (cand[k] == ')') closes++;
                }

                if (closes > opens)
                {
                    urlEnd--;
                    continue;
                }
            }

            break;
        }

        int minLen = isHttp ? 10 : 6;
        if (urlEnd - pos < minLen)
        {
            return false;
        }

        FlushPlain(bufferMem, plainStart, pos, sourceBaseOffset, style, linkTarget: null, arena, ref mark);
        int len = urlEnd - pos;
        string display = buffer.Slice(pos, len).ToString();
        string target = isWww ? "http://" + display : display;
        _links.Add(display, target);
        SourceRange? src = sourceBaseOffset >= 0 ? new SourceRange(sourceBaseOffset + pos, len) : null;
        arena.Add(new StyledSpan(bufferMem.Slice(pos, len), MergeStyle(style, MarkdownStyles.LinkUrl), target, src), ref mark);

        nextPos = urlEnd;
        plainStart = nextPos;
        return true;
    }

    internal static int FindMatchingBracket(ReadOnlySpan<char> buffer, int start, int end)
    {
        int depth = 0;
        int i = start;
        while (i < end)
        {
            char ch = buffer[i];
            if (ch == '\\' && i + 1 < end)
            {
                i += 2;
                continue;
            }

            if (ch == '`')
            {
                int ticks = 0;
                while (i + ticks < end && buffer[i + ticks] == '`')
                {
                    ticks++;
                }

                int s = i + ticks;
                bool closed = false;
                while (s < end)
                {
                    int rel = buffer[s..end].IndexOf('`');
                    if (rel < 0)
                    {
                        break;
                    }

                    int c = s + rel;
                    int r = 0;
                    while (c + r < end && buffer[c + r] == '`')
                    {
                        r++;
                    }

                    if (r == ticks)
                    {
                        i = c + r;
                        closed = true;
                        break;
                    }

                    s = c + r;
                }

                if (!closed)
                {
                    i += ticks;
                }

                continue;
            }

            if (ch == '[')
            {
                depth++;
            }
            else if (ch == ']')
            {
                if (depth == 0)
                {
                    return i;
                }

                depth--;
            }

            i++;
        }

        return -1;
    }

    internal static string ExtractPlainLabel(ReadOnlySpan<char> raw)
    {
        ReadOnlySpan<char> trimmed = raw.Trim();
        if (trimmed.IsEmpty)
        {
            return string.Empty;
        }

        if (trimmed.IndexOfAny(InlineTriggersNoAutolink) < 0)
        {
            return trimmed.ToString();
        }

        StringBuilder sb = new(trimmed.Length);
        int i = 0;
        while (i < trimmed.Length)
        {
            char ch = trimmed[i];
            if (ch == '\\' && i + 1 < trimmed.Length && AsciiPunctuation.Contains(trimmed[i + 1]))
            {
                sb.Append(trimmed[i + 1]);
                i += 2;
                continue;
            }

            if (ch == '`')
            {
                int ticks = 0;
                while (i + ticks < trimmed.Length && trimmed[i + ticks] == '`')
                {
                    ticks++;
                }

                int close = trimmed[(i + ticks)..].IndexOf('`');
                if (close >= 0)
                {
                    sb.Append(trimmed.Slice(i + ticks, close));
                    i += ticks + close + 1;
                    while (i < trimmed.Length && trimmed[i] == '`')
                    {
                        i++;
                    }

                    continue;
                }
            }

            if (ch is '*' or '~')
            {
                i++;
                continue;
            }

            if (ch == '&' && HtmlEntityDecoder.TryDecode(trimmed[i..], out int len, out string dec))
            {
                sb.Append(dec);
                i += len;
                continue;
            }

            sb.Append(ch);
            i++;
        }

        return sb.ToString().Trim();
    }

    private static string UnescapeUrl(ReadOnlySpan<char> raw)
    {
        if (!raw.Contains('\\') && !raw.Contains('&'))
        {
            return raw.ToString();
        }

        StringBuilder sb = new(raw.Length);
        for (int i = 0; i < raw.Length; i++)
        {
            if (raw[i] == '\\' && i + 1 < raw.Length && AsciiPunctuation.Contains(raw[i + 1]))
            {
                sb.Append(raw[++i]);
                continue;
            }

            if (raw[i] == '&' && HtmlEntityDecoder.TryDecode(raw[i..], out int len, out string dec))
            {
                sb.Append(dec);
                i += len - 1;
                continue;
            }

            sb.Append(raw[i]);
        }

        return sb.ToString();
    }

    private static bool IsValidInlineHtmlTag(ReadOnlySpan<char> inner)
    {
        int i = 1;
        while (i < inner.Length && (char.IsAsciiLetterOrDigit(inner[i]) || inner[i] == '-'))
        {
            i++;
        }

        return i == inner.Length || inner[i] is ' ' or '\t' or '/';
    }

    private static bool IsValidClosingHtmlTag(ReadOnlySpan<char> inner)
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

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static TextStyle MergeStyle(TextStyle outer, TextStyle inner)
    {
        ColorSlot fg = inner.Foreground == ColorSlot.ForegroundPrimary ? outer.Foreground : inner.Foreground;
        return new TextStyle(fg, inner.Background ?? outer.Background, outer.Flags | inner.Flags);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void FlushPlain(
        ReadOnlyMemory<char> bufferMem,
        int start,
        int end,
        int sourceBaseOffset,
        TextStyle style,
        string? linkTarget,
        SpanSlabArena arena,
        ref int mark)
    {
        if (end > start)
        {
            EmitRange(bufferMem, start, end - start, sourceBaseOffset, style, linkTarget, arena, ref mark);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void EmitRange(
        ReadOnlyMemory<char> bufferMem,
        int start,
        int length,
        int sourceBaseOffset,
        TextStyle style,
        string? linkTarget,
        SpanSlabArena arena,
        ref int mark)
    {
        SourceRange? src = sourceBaseOffset >= 0 ? new SourceRange(sourceBaseOffset + start, length) : null;
        arena.Add(new StyledSpan(bufferMem.Slice(start, length), style, linkTarget, src), ref mark);
    }
}
