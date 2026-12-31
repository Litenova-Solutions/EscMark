using System.Buffers;
using System.Runtime.CompilerServices;
using System.Text;
using EscMark.Html.Abstractions;
using EscMark.Html.Abstractions.Nodes;
using EscMark.Html.Abstractions.Scanning;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Parsing.Extensions;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Parsing.Extensions;
using EscMark.Markdown.Parsing.Html;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Parsing;

/// <summary>
/// Single-pass zero-allocation CommonMark and GFM inline parser using SIMD <see cref="SearchValues{T}"/> scanning.
/// </summary>
internal sealed class MarkdownInlineParser
{
    private static readonly SearchValues<char> InlineTriggersNoAutolink =
        SearchValues.Create("\\`*_~[!<&$");

    private static readonly SearchValues<char> InlineTriggersWithAutolink =
        SearchValues.Create("\\`*_~[!<&$hHwW");

    private static readonly SearchValues<char> AsciiPunctuation =
        SearchValues.Create("!\"#$%&'()*+,-./:;<=>?@[\\]^_`{|}~");

    private readonly string _source;
    private readonly ReadOnlyMemory<char> _sourceMem;
    private readonly DocumentLinkCollector _links;
    private readonly LinkReferenceMap _references;
    private readonly IHtmlParser _htmlParser;
    private readonly HtmlInlineStyleMapper _htmlStyles;
    private readonly FootnoteCollector? _footnotes;
    private readonly InlineMathConverter _mathConverter = new();
    private byte _activeHeadingLevel;

    public MarkdownInlineParser(
        string source,
        DocumentLinkCollector links,
        LinkReferenceMap references,
        IHtmlParser htmlParser,
        HtmlInlineStyleMapper htmlStyles,
        FootnoteCollector? footnotes = null)
    {
        _source = source;
        _sourceMem = source.AsMemory();
        _links = links;
        _references = references;
        _htmlParser = htmlParser;
        _htmlStyles = htmlStyles;
        _footnotes = footnotes;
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
        ref int mark,
        List<InlineImageEntry>? inlineImages = null,
        byte headingLevel = 0)
    {
        if (length <= 0)
        {
            return;
        }

        byte prevHeading = _activeHeadingLevel;
        _activeHeadingLevel = headingLevel;
        try
        {
            ParseRange(_sourceMem, _source.AsSpan(), start, start + length, sourceBaseOffset: 0, baseStyle, linkTarget, arena, ref mark, inlineImages);
        }
        finally
        {
            _activeHeadingLevel = prevHeading;
        }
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
        ref int mark,
        List<InlineImageEntry>? inlineImages = null)
    {
        if (mem.IsEmpty)
        {
            return;
        }

        ParseRange(mem, mem.Span, 0, mem.Length, sourceBaseOffset, baseStyle, linkTarget, arena, ref mark, inlineImages);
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
        ref int mark,
        List<InlineImageEntry>? inlineImages)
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

            if (ch == '$' && TryParseInlineMath(bufferMem, buffer, i, end, sourceBaseOffset, style, linkTarget, arena, ref mark, ref plainStart, out int nextAfterMath))
            {
                i = nextAfterMath;
                continue;
            }

            if ((ch == '!' && i + 1 < end && buffer[i + 1] == '[')
                && TryParseImage(bufferMem, buffer, i, end, sourceBaseOffset, style, linkTarget, arena, ref mark, ref plainStart, inlineImages, out int nextAfterImage))
            {
                i = nextAfterImage;
                continue;
            }

            if (ch == '[' && linkTarget is null
                && _footnotes is { IsEmpty: false }
                && i + 3 < end && buffer[i + 1] == '^'
                && TryParseFootnoteRef(bufferMem, buffer, i, end, sourceBaseOffset, style, arena, ref mark, ref plainStart, out int nextAfterFootnote))
            {
                i = nextAfterFootnote;
                continue;
            }

            if (ch == '[' && linkTarget is null
                && TryParseLink(bufferMem, buffer, i, end, sourceBaseOffset, style, arena, ref mark, ref plainStart, inlineImages, out int nextAfterLink))
            {
                i = nextAfterLink;
                continue;
            }

            if ((ch is '*' or '_' or '~')
                && TryParseEmphasis(bufferMem, buffer, i, end, start, sourceBaseOffset, style, linkTarget, arena, ref mark, ref plainStart, inlineImages, out int nextAfterEmph))
            {
                i = nextAfterEmph;
                continue;
            }

            if (ch == '<' && TryParseAngleAutolinkOrHtml(bufferMem, buffer, i, end, sourceBaseOffset, style, linkTarget, arena, ref mark, ref plainStart, inlineImages, out int nextAfterAngle))
            {
                i = nextAfterAngle;
                continue;
            }

            if (ch == '&' && _htmlParser.Entities.TryDecode(buffer[i..end], out int entityLen, out string decoded))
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
        List<InlineImageEntry>? inlineImages,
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

        ParseRange(bufferMem, buffer, contentStart, closePos, sourceBaseOffset, innerStyle, linkTarget, arena, ref mark, inlineImages);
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
        List<InlineImageEntry>? inlineImages,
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

        // Check for linked inline image: [![alt](imgUrl)](linkUrl)
        ReadOnlySpan<char> innerLabel = buffer.Slice(pos + 1, closeBracket - (pos + 1)).Trim();
        if (innerLabel.Length >= 5 && innerLabel[0] == '!' && innerLabel[1] == '[')
        {
            int innerClose = FindMatchingBracket(innerLabel, 2, innerLabel.Length);
            if (innerClose >= 2 && innerClose + 1 < innerLabel.Length && innerLabel[innerClose + 1] == '('
                && TryParseInlineDestination(innerLabel, innerClose + 1, innerLabel.Length, out string imgUrl, out int innerAfter)
                && innerAfter == innerLabel.Length
                && imgUrl.Length > 0)
            {
                string alt = ExtractPlainLabel(innerLabel.Slice(2, innerClose - 2));
                string displayAlt = string.IsNullOrWhiteSpace(alt) ? UrlHumanizer.Humanize(url.Length > 0 ? url : imgUrl) : alt;
                string? targetUrl = url.Length > 0 ? url : null;
                if (targetUrl is not null)
                {
                    _links.Add(displayAlt, targetUrl);
                }

                EmitInlineImageSpan(
                    imgUrl,
                    alt,
                    targetUrl,
                    widthPx: null,
                    heightPx: null,
                    widthPercent: null,
                    sourceOffset: sourceBaseOffset >= 0 ? sourceBaseOffset + pos : pos,
                    sourceLength: linkEnd - pos,
                    arena,
                    ref mark,
                    inlineImages,
                    _activeHeadingLevel);

                nextPos = linkEnd;
                plainStart = nextPos;
                return true;
            }
        }

        string labelText = ExtractPlainLabel(buffer.Slice(pos + 1, closeBracket - (pos + 1)));
        _links.Add(labelText, url);

        TextStyle effectiveLink = MergeStyle(style, MarkdownStyles.LinkUrl);
        string? target = url.Length > 0 ? url : null;
        if (closeBracket > pos + 1)
        {
            ParseRange(bufferMem, buffer, pos + 1, closeBracket, sourceBaseOffset, effectiveLink, target, arena, ref mark, inlineImages);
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
        List<InlineImageEntry>? inlineImages,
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
        string? effectiveLink = linkTarget ?? (url.Length > 0 ? url : null);
        EmitInlineImageSpan(
            url,
            label,
            effectiveLink,
            widthPx: null,
            heightPx: null,
            widthPercent: null,
            sourceOffset: sourceBaseOffset >= 0 ? sourceBaseOffset + pos : pos,
            sourceLength: imgEnd - pos,
            arena,
            ref mark,
            inlineImages,
            _activeHeadingLevel);

        nextPos = imgEnd;
        plainStart = nextPos;
        return true;
    }

    internal static void EmitInlineImageSpan(
        string imgUrl,
        string altText,
        string? linkTarget,
        int? widthPx,
        int? heightPx,
        int? widthPercent,
        int sourceOffset,
        int sourceLength,
        SpanSlabArena arena,
        ref int mark,
        List<InlineImageEntry>? inlineImages,
        byte headingLevel = 0)
    {
        int cols = ImageSourceClassifier.ComputeInlineImageWidthCols(widthPx, altText, headingLevel, imgUrl);
        string placeholder = ImageSourceClassifier.BuildInlinePlaceholderLabel(altText, cols);
        TextStyle imgStyle = new(
            ColorSlot.AccentBlue,
            ColorSlot.Surface,
            TextStyleFlags.Bold | TextStyleFlags.InlineImage | TextStyleFlags.NonSelectable);
        SourceRange? src = sourceOffset >= 0 ? new SourceRange(sourceOffset, Math.Max(1, sourceLength)) : null;
        arena.Add(new StyledSpan(placeholder, imgStyle, linkTarget, src), ref mark);

        inlineImages?.Add(new InlineImageEntry
        {
            Source = imgUrl,
            AltText = altText,
            LinkTarget = linkTarget,
            PreferredWidthPx = widthPx,
            PreferredHeightPx = heightPx,
            WidthPercent = widthPercent,
            ThemeVisibility = ImageSourceClassifier.Classify(imgUrl),
            SourceOffset = Math.Max(0, sourceOffset),
        });
    }

    private bool TryParseInlineMath(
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
        // Skip display math delimiter $$ here.
        if (pos + 1 < end && buffer[pos + 1] == '$')
        {
            return false;
        }

        // Opening $ must not be followed by whitespace.
        if (pos + 1 >= end || char.IsWhiteSpace(buffer[pos + 1]))
        {
            return false;
        }

        int search = pos + 1;
        int closePos = -1;
        while (search < end)
        {
            char c = buffer[search];
            if (c is '\n' or '\r')
            {
                return false;
            }

            if (c == '\\' && search + 1 < end)
            {
                search += 2;
                continue;
            }

            if (c == '$')
            {
                // Closing $ must not be preceded by whitespace and not followed by ASCII digit.
                if (search > pos + 1
                    && !char.IsWhiteSpace(buffer[search - 1])
                    && (search + 1 >= end || !char.IsAsciiDigit(buffer[search + 1])))
                {
                    closePos = search;
                    break;
                }

                return false;
            }

            search++;
        }

        if (closePos <= pos + 1)
        {
            return false;
        }

        ReadOnlySpan<char> tex = buffer.Slice(pos + 1, closePos - (pos + 1));
        string rendered = _mathConverter.ConvertToUnicode(tex);
        if (rendered.Length == 0)
        {
            return false;
        }

        FlushPlain(bufferMem, plainStart, pos, sourceBaseOffset, style, linkTarget, arena, ref mark);
        TextStyle mathStyle = new(ColorSlot.AccentCyan, style.Background, style.Flags | TextStyleFlags.Italic);
        SourceRange? src = sourceBaseOffset >= 0 ? new SourceRange(sourceBaseOffset + pos, (closePos + 1) - pos) : null;
        arena.Add(new StyledSpan(rendered, mathStyle, linkTarget, src), ref mark);

        nextPos = closePos + 1;
        plainStart = nextPos;
        return true;
    }

    private bool TryParseFootnoteRef(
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
        if (_footnotes is null)
        {
            return false;
        }

        int close = buffer[(pos + 2)..end].IndexOf(']');
        if (close <= 0)
        {
            return false;
        }

        ReadOnlySpan<char> idSpan = buffer.Slice(pos + 2, close);
        if (idSpan.Contains(' ') || idSpan.Contains('\t') || idSpan.Contains('['))
        {
            return false;
        }

        if (!_footnotes.TryRegisterReference(idSpan, out int num, out string normalizedId))
        {
            return false;
        }

        FlushPlain(bufferMem, plainStart, pos, sourceBaseOffset, style, linkTarget: null, arena, ref mark);
        string target = $"#fn-{normalizedId}";
        SourceRange? src = sourceBaseOffset >= 0 ? new SourceRange(sourceBaseOffset + pos, close + 3) : null;
        arena.Add(new StyledSpan($"[{num}]", MergeStyle(style, MarkdownStyles.LinkUrl), target, src), ref mark);

        nextPos = pos + 2 + close + 1;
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

    internal bool TryParseInlineDestination(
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
        List<InlineImageEntry>? inlineImages,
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

        // Inline HTML comments, formatting tags, void tags, inline images, and fallback raw tags
        if (_htmlParser.InlineScanner.TryScanInline(buffer[..end], pos, out HtmlInlineMatch htmlMatch))
        {
            switch (htmlMatch.Kind)
            {
                case HtmlInlineMatchKind.Comment:
                    FlushPlain(bufferMem, plainStart, pos, sourceBaseOffset, style, linkTarget, arena, ref mark);
                    nextPos = htmlMatch.NextPosition;
                    plainStart = nextPos;
                    return true;

                case HtmlInlineMatchKind.InlineImage when htmlMatch.Image is { } imgData:
                    FlushPlain(bufferMem, plainStart, pos, sourceBaseOffset, style, linkTarget, arena, ref mark);
                    EmitInlineImageSpan(
                        imgData.Source,
                        imgData.AltText,
                        linkTarget,
                        imgData.WidthPx,
                        imgData.HeightPx,
                        imgData.WidthPercent,
                        sourceOffset: sourceBaseOffset >= 0 ? sourceBaseOffset + pos : pos,
                        sourceLength: htmlMatch.NextPosition - pos,
                        arena,
                        ref mark,
                        inlineImages,
                        _activeHeadingLevel);
                    nextPos = htmlMatch.NextPosition;
                    plainStart = nextPos;
                    return true;

                case HtmlInlineMatchKind.VoidTag when htmlMatch.TagKind == HtmlTagKind.Br:
                    FlushPlain(bufferMem, plainStart, pos, sourceBaseOffset, style, linkTarget, arena, ref mark);
                    arena.Add(new StyledSpan(" ", style, linkTarget), ref mark);
                    nextPos = htmlMatch.NextPosition;
                    plainStart = nextPos;
                    return true;

                case HtmlInlineMatchKind.PairedTag:
                {
                    TextStyle innerStyle;
                    string? innerLink = linkTarget;
                    if (htmlMatch.TagKind == HtmlTagKind.A && htmlMatch.Href is not null)
                    {
                        innerStyle = MergeStyle(style, MarkdownStyles.LinkUrl);
                        innerLink = htmlMatch.Href;
                    }
                    else if (htmlMatch.TagKind == HtmlTagKind.Span)
                    {
                        innerStyle = style;
                    }
                    else if (!_htmlStyles.TryMapInlineStyle(htmlMatch.TagKind, style, out innerStyle))
                    {
                        break;
                    }

                    FlushPlain(bufferMem, plainStart, pos, sourceBaseOffset, style, linkTarget, arena, ref mark);
                    int innerEnd = htmlMatch.InnerStart + htmlMatch.InnerLength;
                    if (innerLink is not null && innerLink != linkTarget)
                    {
                        string display = _htmlParser.Entities.Decode(buffer[htmlMatch.InnerStart..innerEnd]).Trim();
                        if (display.Length > 0)
                        {
                            _links.Add(display, innerLink);
                        }
                    }

                    ParseRange(bufferMem, buffer, htmlMatch.InnerStart, innerEnd, sourceBaseOffset, innerStyle, innerLink, arena, ref mark, inlineImages);
                    nextPos = htmlMatch.NextPosition;
                    plainStart = nextPos;
                    return true;
                }

                case HtmlInlineMatchKind.RawTag:
                    FlushPlain(bufferMem, plainStart, pos, sourceBaseOffset, style, linkTarget, arena, ref mark);
                    SourceRange? rawSrc = sourceBaseOffset >= 0 ? new SourceRange(sourceBaseOffset + pos, htmlMatch.NextPosition - pos) : null;
                    arena.Add(new StyledSpan(bufferMem.Slice(pos, htmlMatch.NextPosition - pos), MarkdownStyles.RawHtml, linkTarget, rawSrc), ref mark);
                    nextPos = htmlMatch.NextPosition;
                    plainStart = nextPos;
                    return true;
            }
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

    internal string ExtractPlainLabel(ReadOnlySpan<char> raw)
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

            if (ch == '&' && _htmlParser.Entities.TryDecode(trimmed[i..], out int len, out string dec))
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

    private string UnescapeUrl(ReadOnlySpan<char> raw)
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

            if (raw[i] == '&' && _htmlParser.Entities.TryDecode(raw[i..], out int len, out string dec))
            {
                sb.Append(dec);
                i += len - 1;
                continue;
            }

            sb.Append(raw[i]);
        }

        return sb.ToString();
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
