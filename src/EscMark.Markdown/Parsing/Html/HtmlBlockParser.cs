using System.Text;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Parsing.Html;

/// <summary>
/// Ahead-of-time zero-browser HTML subset parser turning GitHub-flavored Markdown HTML blocks
/// (<c>&lt;div align&gt;</c>, <c>&lt;picture&gt;</c>, <c>&lt;img&gt;</c>, <c>&lt;p&gt;</c>, <c>&lt;a&gt;</c>,
/// <c>&lt;details&gt;</c>/<c>&lt;summary&gt;</c>, <c>&lt;table&gt;</c>, headings, lists, and inline formatting)
/// directly into native <see cref="MarkdownBlock"/> nodes.
/// </summary>
internal sealed class HtmlBlockParser
{
    private static readonly TextStyle DisclosureChevronStyle = new(ColorSlot.AccentBlue, Flags: TextStyleFlags.Bold | TextStyleFlags.NonSelectable);
    private static readonly TextStyle DisclosureTitleStyle = new(ColorSlot.ForegroundBright, Flags: TextStyleFlags.Bold);
    private static readonly TextStyle BadgePillStyle = new(ColorSlot.AccentBlue, ColorSlot.Surface, TextStyleFlags.Bold);
    private static readonly TextStyle KeycapStyle = new(ColorSlot.AccentCyan, ColorSlot.Surface, TextStyleFlags.Bold);
    private static readonly TextStyle MarkHighlightStyle = new(ColorSlot.ForegroundBright, ColorSlot.AccentOrange);

    private readonly ReadOnlyMemory<char> _sourceMem;
    private readonly MarkdownInlineParser _inlines;
    private readonly SpanSlabArena _arena;
    private readonly List<MarkdownBlock> _blocks;

    public HtmlBlockParser(
        ReadOnlyMemory<char> sourceMem,
        MarkdownInlineParser inlines,
        SpanSlabArena arena,
        List<MarkdownBlock> blocks)
    {
        _sourceMem = sourceMem;
        _inlines = inlines;
        _arena = arena;
        _blocks = blocks;
    }

    public void ParseBlock(int sliceStart, int sliceLength, int bqDepth, int? sourceLine)
    {
        if (sliceLength <= 0)
        {
            return;
        }

        ReadOnlySpan<char> html = _sourceMem.Span.Slice(sliceStart, sliceLength);
        ParseNodes(html, sliceStart, bqDepth, sourceLine, centered: false, baseStyle: MarkdownStyles.Plain, linkTarget: null);
    }

    private void ParseNodes(
        ReadOnlySpan<char> html,
        int baseOffset,
        int bqDepth,
        int? sourceLine,
        bool centered,
        TextStyle baseStyle,
        string? linkTarget)
    {
        int mark = _arena.Begin();
        bool hasInlineContent = false;
        int inlineFirstOffset = baseOffset;
        int pos = 0;

        while (pos < html.Length)
        {
            int relLt = html[pos..].IndexOf('<');
            if (relLt < 0)
            {
                AppendNormalizedInlineText(html[pos..], baseOffset + pos, baseStyle, linkTarget, ref mark, ref hasInlineContent, ref inlineFirstOffset);
                break;
            }

            if (relLt > 0)
            {
                AppendNormalizedInlineText(html.Slice(pos, relLt), baseOffset + pos, baseStyle, linkTarget, ref mark, ref hasInlineContent, ref inlineFirstOffset);
                pos += relLt;
            }

            if (!HtmlTagScanner.TryReadTag(html, pos, out HtmlTagScanner.HtmlTagToken tok, out int nextPos))
            {
                AppendNormalizedInlineText(html.Slice(pos, 1), baseOffset + pos, baseStyle, linkTarget, ref mark, ref hasInlineContent, ref inlineFirstOffset);
                pos++;
                continue;
            }

            if (tok.Kind == HtmlTagScanner.TagKind.Comment)
            {
                pos = nextPos;
                continue;
            }

            if (tok.Kind == HtmlTagScanner.TagKind.Close)
            {
                pos = nextPos;
                continue;
            }

            ReadOnlySpan<char> name = tok.Name;
            int? nodeLine = sourceLine is { } baseLine ? baseLine + CountNewlines(html[..pos]) : null;

            if (name.Equals("script", StringComparison.OrdinalIgnoreCase)
                || name.Equals("style", StringComparison.OrdinalIgnoreCase)
                || name.Equals("noscript", StringComparison.OrdinalIgnoreCase))
            {
                pos = HtmlTagScanner.FindMatchingCloseTag(html, nextPos, name, out _, out int afterSkip)
                    ? afterSkip
                    : html.Length;
                continue;
            }

            if (name.Equals("br", StringComparison.OrdinalIgnoreCase))
            {
                FlushInlineParagraph(ref mark, ref hasInlineContent, inlineFirstOffset, bqDepth, nodeLine, centered);
                pos = nextPos;
                continue;
            }

            if (name.Equals("hr", StringComparison.OrdinalIgnoreCase))
            {
                FlushInlineParagraph(ref mark, ref hasInlineContent, inlineFirstOffset, bqDepth, nodeLine, centered);
                EnsureBlankSpacing(bqDepth, baseOffset + pos);
                _blocks.Add(new MarkdownBlock.HorizontalRule
                {
                    BlockquoteDepth = bqDepth,
                    SourceOffset = baseOffset + pos,
                    SourceLine = nodeLine,
                });
                pos = nextPos;
                continue;
            }

            if (name.Equals("picture", StringComparison.OrdinalIgnoreCase))
            {
                FlushInlineParagraph(ref mark, ref hasInlineContent, inlineFirstOffset, bqDepth, nodeLine, centered);
                int picEnd = nextPos;
                if (tok.Kind == HtmlTagScanner.TagKind.Open
                    && HtmlTagScanner.FindMatchingCloseTag(html, nextPos, name, out int innerEnd, out int afterClose))
                {
                    ParsePictureBlock(html[nextPos..innerEnd], baseOffset + pos, bqDepth, nodeLine, centered, linkTarget);
                    picEnd = afterClose;
                }

                pos = picEnd;
                continue;
            }

            if (name.Equals("img", StringComparison.OrdinalIgnoreCase))
            {
                HandleImageTag(tok.Attributes, baseOffset + pos, bqDepth, nodeLine, centered, linkTarget, ref mark, ref hasInlineContent, ref inlineFirstOffset);
                pos = nextPos;
                continue;
            }

            if (name.Equals("table", StringComparison.OrdinalIgnoreCase)
                && tok.Kind == HtmlTagScanner.TagKind.Open
                && HtmlTagScanner.FindMatchingCloseTag(html, nextPos, name, out int tableInnerEnd, out int afterTable))
            {
                FlushInlineParagraph(ref mark, ref hasInlineContent, inlineFirstOffset, bqDepth, nodeLine, centered);
                ParseHtmlTable(html[nextPos..tableInnerEnd], baseOffset + pos, bqDepth, nodeLine);
                pos = afterTable;
                continue;
            }

            if (name.Equals("details", StringComparison.OrdinalIgnoreCase))
            {
                FlushInlineParagraph(ref mark, ref hasInlineContent, inlineFirstOffset, bqDepth, nodeLine, centered);
                if (tok.Kind == HtmlTagScanner.TagKind.Open
                    && HtmlTagScanner.FindMatchingCloseTag(html, nextPos, name, out int detailsInnerEnd, out int afterDetails))
                {
                    int? childStartLine = sourceLine is { } sl ? sl + CountNewlines(html[..nextPos]) : null;
                    ParseNodes(html[nextPos..detailsInnerEnd], baseOffset + nextPos, bqDepth, childStartLine, centered, baseStyle, linkTarget);
                    pos = afterDetails;
                }
                else
                {
                    pos = nextPos;
                }

                continue;
            }

            if (name.Equals("summary", StringComparison.OrdinalIgnoreCase)
                && tok.Kind == HtmlTagScanner.TagKind.Open
                && HtmlTagScanner.FindMatchingCloseTag(html, nextPos, name, out int sumInnerEnd, out int afterSummary))
            {
                FlushInlineParagraph(ref mark, ref hasInlineContent, inlineFirstOffset, bqDepth, nodeLine, centered);
                EmitSummaryBlock(html[nextPos..sumInnerEnd], baseOffset + pos, bqDepth, nodeLine, centered);
                pos = afterSummary;
                continue;
            }

            if (TryGetHeadingLevel(name, out byte headingLevel)
                && tok.Kind == HtmlTagScanner.TagKind.Open
                && HtmlTagScanner.FindMatchingCloseTag(html, nextPos, name, out int hInnerEnd, out int afterHeading))
            {
                FlushInlineParagraph(ref mark, ref hasInlineContent, inlineFirstOffset, bqDepth, nodeLine, centered);
                bool hCentered = centered || IsAlignCenter(tok.Attributes);
                EmitHeadingBlock(html[nextPos..hInnerEnd], baseOffset + pos, headingLevel, bqDepth, nodeLine, hCentered);
                pos = afterHeading;
                continue;
            }

            if ((name.Equals("ul", StringComparison.OrdinalIgnoreCase) || name.Equals("ol", StringComparison.OrdinalIgnoreCase))
                && tok.Kind == HtmlTagScanner.TagKind.Open
                && HtmlTagScanner.FindMatchingCloseTag(html, nextPos, name, out int listInnerEnd, out int afterList))
            {
                FlushInlineParagraph(ref mark, ref hasInlineContent, inlineFirstOffset, bqDepth, nodeLine, centered);
                int? childStartLine = sourceLine is { } sl ? sl + CountNewlines(html[..nextPos]) : null;
                ParseHtmlList(html[nextPos..listInnerEnd], baseOffset + nextPos, bqDepth, childStartLine, isOrdered: name.Equals("ol", StringComparison.OrdinalIgnoreCase));
                pos = afterList;
                continue;
            }

            if (name.Equals("blockquote", StringComparison.OrdinalIgnoreCase)
                && tok.Kind == HtmlTagScanner.TagKind.Open
                && HtmlTagScanner.FindMatchingCloseTag(html, nextPos, name, out int bqInnerEnd, out int afterBq))
            {
                FlushInlineParagraph(ref mark, ref hasInlineContent, inlineFirstOffset, bqDepth, nodeLine, centered);
                int? childStartLine = sourceLine is { } sl ? sl + CountNewlines(html[..nextPos]) : null;
                ParseNodes(html[nextPos..bqInnerEnd], baseOffset + nextPos, bqDepth + 1, childStartLine, centered, baseStyle, linkTarget);
                pos = afterBq;
                continue;
            }

            if (IsBlockContainer(name)
                && tok.Kind == HtmlTagScanner.TagKind.Open
                && HtmlTagScanner.FindMatchingCloseTag(html, nextPos, name, out int blockInnerEnd, out int afterBlock))
            {
                FlushInlineParagraph(ref mark, ref hasInlineContent, inlineFirstOffset, bqDepth, nodeLine, centered);
                bool childCentered = centered || name.Equals("center", StringComparison.OrdinalIgnoreCase) || IsAlignCenter(tok.Attributes);
                int? childStartLine = sourceLine is { } sl ? sl + CountNewlines(html[..nextPos]) : null;
                ParseNodes(html[nextPos..blockInnerEnd], baseOffset + nextPos, bqDepth, childStartLine, childCentered, baseStyle, linkTarget);
                pos = afterBlock;
                continue;
            }

            // Inline container tags: <a>, <strong>, <b>, <em>, <i>, <code>, <kbd>, <del>, <s>, <u>, <mark>, <span>, <sup>, <sub>
            if (tok.Kind == HtmlTagScanner.TagKind.Open
                && HtmlTagScanner.FindMatchingCloseTag(html, nextPos, name, out int inlineInnerEnd, out int afterInline))
            {
                ReadOnlySpan<char> innerHtml = html[nextPos..inlineInnerEnd];
                if (name.Equals("a", StringComparison.OrdinalIgnoreCase))
                {
                    string? href = HtmlTagScanner.TryGetAttribute(tok.Attributes, "href", out string h) && !string.IsNullOrWhiteSpace(h)
                        ? h.Trim()
                        : linkTarget;
                    AppendInlineHtml(innerHtml, baseOffset + nextPos, MergeInlineStyle(baseStyle, MarkdownStyles.LinkUrl), href, ref mark, ref hasInlineContent, ref inlineFirstOffset);
                    pos = afterInline;
                    continue;
                }

                TextStyle childStyle = ApplyInlineTagStyle(name, baseStyle);
                AppendInlineHtml(innerHtml, baseOffset + nextPos, childStyle, linkTarget, ref mark, ref hasInlineContent, ref inlineFirstOffset);
                pos = afterInline;
                continue;
            }

            pos = nextPos;
        }

        FlushInlineParagraph(ref mark, ref hasInlineContent, inlineFirstOffset, bqDepth, sourceLine, centered);
    }

    private void AppendInlineHtml(
        ReadOnlySpan<char> html,
        int baseOffset,
        TextStyle style,
        string? linkTarget,
        ref int mark,
        ref bool hasInlineContent,
        ref int inlineFirstOffset)
    {
        int pos = 0;
        while (pos < html.Length)
        {
            int relLt = html[pos..].IndexOf('<');
            if (relLt < 0)
            {
                AppendNormalizedInlineText(html[pos..], baseOffset + pos, style, linkTarget, ref mark, ref hasInlineContent, ref inlineFirstOffset);
                break;
            }

            if (relLt > 0)
            {
                AppendNormalizedInlineText(html.Slice(pos, relLt), baseOffset + pos, style, linkTarget, ref mark, ref hasInlineContent, ref inlineFirstOffset);
                pos += relLt;
            }

            if (!HtmlTagScanner.TryReadTag(html, pos, out HtmlTagScanner.HtmlTagToken tok, out int nextPos))
            {
                AppendNormalizedInlineText(html.Slice(pos, 1), baseOffset + pos, style, linkTarget, ref mark, ref hasInlineContent, ref inlineFirstOffset);
                pos++;
                continue;
            }

            if (tok.Kind is HtmlTagScanner.TagKind.Comment or HtmlTagScanner.TagKind.Close)
            {
                pos = nextPos;
                continue;
            }

            if (tok.Name.Equals("br", StringComparison.OrdinalIgnoreCase))
            {
                if (hasInlineContent)
                {
                    _arena.Add(new StyledSpan(" ", style, linkTarget), ref mark);
                }

                pos = nextPos;
                continue;
            }

            if (tok.Name.Equals("img", StringComparison.OrdinalIgnoreCase))
            {
                AppendInlineImageBadge(tok.Attributes, baseOffset + pos, linkTarget, ref mark, ref hasInlineContent, ref inlineFirstOffset);
                pos = nextPos;
                continue;
            }

            if (tok.Kind == HtmlTagScanner.TagKind.Open
                && HtmlTagScanner.FindMatchingCloseTag(html, nextPos, tok.Name, out int innerEnd, out int afterClose))
            {
                string? nextLink = linkTarget;
                TextStyle nextStyle = style;
                if (tok.Name.Equals("a", StringComparison.OrdinalIgnoreCase))
                {
                    if (HtmlTagScanner.TryGetAttribute(tok.Attributes, "href", out string h) && !string.IsNullOrWhiteSpace(h))
                    {
                        nextLink = h.Trim();
                    }

                    nextStyle = MergeInlineStyle(style, MarkdownStyles.LinkUrl);
                }
                else
                {
                    nextStyle = ApplyInlineTagStyle(tok.Name, style);
                }

                AppendInlineHtml(html[nextPos..innerEnd], baseOffset + nextPos, nextStyle, nextLink, ref mark, ref hasInlineContent, ref inlineFirstOffset);
                pos = afterClose;
                continue;
            }

            pos = nextPos;
        }
    }

    private void ParsePictureBlock(
        ReadOnlySpan<char> innerHtml,
        int sourceOffset,
        int bqDepth,
        int? sourceLine,
        bool centered,
        string? linkTarget)
    {
        string? darkSource = null;
        string? lightSource = null;
        string? fallbackSource = null;
        string altText = string.Empty;
        int? prefW = null;
        int? prefH = null;

        int pos = 0;
        while (pos < innerHtml.Length)
        {
            int rel = innerHtml[pos..].IndexOf('<');
            if (rel < 0)
            {
                break;
            }

            pos += rel;
            if (!HtmlTagScanner.TryReadTag(innerHtml, pos, out HtmlTagScanner.HtmlTagToken tok, out int next))
            {
                pos++;
                continue;
            }

            if (tok.Name.Equals("source", StringComparison.OrdinalIgnoreCase))
            {
                if (HtmlTagScanner.TryGetAttribute(tok.Attributes, "srcset", out string srcset)
                    && !string.IsNullOrWhiteSpace(srcset))
                {
                    string candidate = ExtractFirstSrcsetUrl(srcset);
                    if (HtmlTagScanner.TryGetAttribute(tok.Attributes, "media", out string media))
                    {
                        if (media.Contains("dark", StringComparison.OrdinalIgnoreCase))
                        {
                            darkSource ??= candidate;
                        }
                        else if (media.Contains("light", StringComparison.OrdinalIgnoreCase))
                        {
                            lightSource ??= candidate;
                        }
                    }
                    else
                    {
                        fallbackSource ??= candidate;
                    }
                }
            }
            else if (tok.Name.Equals("img", StringComparison.OrdinalIgnoreCase))
            {
                if (HtmlTagScanner.TryGetAttribute(tok.Attributes, "src", out string src) && !string.IsNullOrWhiteSpace(src))
                {
                    fallbackSource = src.Trim();
                }

                if (HtmlTagScanner.TryGetAttribute(tok.Attributes, "alt", out string alt))
                {
                    altText = alt.Trim();
                }

                if (HtmlTagScanner.TryGetIntAttribute(tok.Attributes, "width", out int w))
                {
                    prefW = w;
                }

                if (HtmlTagScanner.TryGetIntAttribute(tok.Attributes, "height", out int h))
                {
                    prefH = h;
                }
            }

            pos = next;
        }

        string? resolved = fallbackSource ?? darkSource ?? lightSource;
        if (string.IsNullOrWhiteSpace(resolved))
        {
            return;
        }

        EnsureBlankSpacing(bqDepth, sourceOffset);
        _blocks.Add(new MarkdownBlock.Image
        {
            Source = resolved,
            DarkSource = darkSource,
            LightSource = lightSource,
            AltText = altText,
            LinkTarget = linkTarget,
            PreferredWidthPx = prefW,
            PreferredHeightPx = prefH,
            Centered = centered,
            BlockquoteDepth = bqDepth,
            SourceOffset = sourceOffset,
            SourceLine = sourceLine,
        });
    }

    private void HandleImageTag(
        ReadOnlySpan<char> attrs,
        int sourceOffset,
        int bqDepth,
        int? sourceLine,
        bool centered,
        string? linkTarget,
        ref int mark,
        ref bool hasInlineContent,
        ref int inlineFirstOffset)
    {
        if (!HtmlTagScanner.TryGetAttribute(attrs, "src", out string src) || string.IsNullOrWhiteSpace(src))
        {
            return;
        }

        string trimmedSrc = src.Trim();
        bool isRemote = trimmedSrc.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || trimmedSrc.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

        if (isRemote || hasInlineContent)
        {
            AppendInlineImageBadge(attrs, sourceOffset, linkTarget, ref mark, ref hasInlineContent, ref inlineFirstOffset);
            return;
        }

        HtmlTagScanner.TryGetAttribute(attrs, "alt", out string alt);
        int? prefW = HtmlTagScanner.TryGetIntAttribute(attrs, "width", out int w) ? w : null;
        int? prefH = HtmlTagScanner.TryGetIntAttribute(attrs, "height", out int h) ? h : null;
        bool imgCentered = centered || IsAlignCenter(attrs);

        EnsureBlankSpacing(bqDepth, sourceOffset);
        _blocks.Add(new MarkdownBlock.Image
        {
            Source = trimmedSrc,
            AltText = alt.Trim(),
            LinkTarget = linkTarget,
            PreferredWidthPx = prefW,
            PreferredHeightPx = prefH,
            Centered = imgCentered,
            BlockquoteDepth = bqDepth,
            SourceOffset = sourceOffset,
            SourceLine = sourceLine,
        });
    }

    private void AppendInlineImageBadge(
        ReadOnlySpan<char> attrs,
        int sourceOffset,
        string? linkTarget,
        ref int mark,
        ref bool hasInlineContent,
        ref int inlineFirstOffset)
    {
        HtmlTagScanner.TryGetAttribute(attrs, "alt", out string alt);
        HtmlTagScanner.TryGetAttribute(attrs, "src", out string src);
        string label = !string.IsNullOrWhiteSpace(alt)
            ? alt.Trim()
            : !string.IsNullOrWhiteSpace(linkTarget)
                ? UrlHumanizer.Humanize(linkTarget)
                : !string.IsNullOrWhiteSpace(src)
                    ? UrlHumanizer.Humanize(src)
                    : string.Empty;

        if (string.IsNullOrEmpty(label))
        {
            return;
        }

        if (!hasInlineContent)
        {
            inlineFirstOffset = sourceOffset;
            hasInlineContent = true;
        }
        else
        {
            _arena.Add(new StyledSpan("  ", MarkdownStyles.NonSelectablePadding), ref mark);
        }

        string? target = !string.IsNullOrWhiteSpace(linkTarget) ? linkTarget : !string.IsNullOrWhiteSpace(src) ? src.Trim() : null;
        if (target is not null)
        {
            _inlines.RegisterLink(label, target);
        }

        _arena.Add(new StyledSpan($" {label} ", BadgePillStyle, target, new SourceRange(sourceOffset, 1)), ref mark);
    }

    private void EmitSummaryBlock(ReadOnlySpan<char> innerHtml, int sourceOffset, int bqDepth, int? sourceLine, bool centered)
    {
        EnsureBlankSpacing(bqDepth, sourceOffset);
        int mark = _arena.Begin();
        _arena.Add(new StyledSpan("▾ ", DisclosureChevronStyle), ref mark);
        bool hasContent = true;
        int firstOff = sourceOffset;
        AppendInlineHtml(innerHtml, sourceOffset, DisclosureTitleStyle, linkTarget: null, ref mark, ref hasContent, ref firstOff);
        _blocks.Add(new MarkdownBlock.StyledText
        {
            Spans = _arena.Commit(mark),
            BlockquoteDepth = bqDepth,
            ListMarkerWidth = 2,
            Centered = centered,
            SourceOffset = sourceOffset,
            SourceLine = sourceLine,
        });
    }

    private void EmitHeadingBlock(ReadOnlySpan<char> innerHtml, int sourceOffset, byte level, int bqDepth, int? sourceLine, bool centered)
    {
        EnsureBlankSpacing(bqDepth, sourceOffset);
        int mark = _arena.Begin();
        bool hasContent = false;
        int firstOff = sourceOffset;
        AppendInlineHtml(innerHtml, sourceOffset, MarkdownStyles.ForHeadingLevel(level), linkTarget: null, ref mark, ref hasContent, ref firstOff);
        ReadOnlyMemory<StyledSpan> spans = _arena.Commit(mark);
        if (spans.IsEmpty)
        {
            return;
        }

        _blocks.Add(new MarkdownBlock.Heading
        {
            Spans = spans,
            Level = level,
            Centered = centered,
            BlockquoteDepth = bqDepth,
            SourceOffset = sourceOffset,
            SourceLine = sourceLine,
        });
    }

    private void ParseHtmlList(ReadOnlySpan<char> listHtml, int baseOffset, int bqDepth, int? sourceLine, bool isOrdered)
    {
        EnsureBlankSpacing(bqDepth, baseOffset);
        int ordinal = 1;
        int pos = 0;
        while (pos < listHtml.Length)
        {
            int rel = listHtml[pos..].IndexOf('<');
            if (rel < 0)
            {
                break;
            }

            pos += rel;
            if (!HtmlTagScanner.TryReadTag(listHtml, pos, out HtmlTagScanner.HtmlTagToken tok, out int next))
            {
                pos++;
                continue;
            }

            if (tok.Name.Equals("li", StringComparison.OrdinalIgnoreCase)
                && tok.Kind == HtmlTagScanner.TagKind.Open
                && HtmlTagScanner.FindMatchingCloseTag(listHtml, next, tok.Name, out int innerEnd, out int afterLi))
            {
                string bullet = isOrdered ? $"{ordinal++}. " : "• ";
                int mark = _arena.Begin();
                _arena.Add(new StyledSpan(bullet, MarkdownStyles.ListMarker), ref mark);
                bool hasContent = false;
                int firstOff = baseOffset + pos;
                AppendInlineHtml(listHtml[next..innerEnd], baseOffset + next, MarkdownStyles.Plain, linkTarget: null, ref mark, ref hasContent, ref firstOff);
                _blocks.Add(new MarkdownBlock.StyledText
                {
                    Spans = _arena.Commit(mark),
                    BlockquoteDepth = bqDepth,
                    ListMarkerWidth = bullet.Length,
                    SourceOffset = baseOffset + pos,
                    SourceLine = sourceLine,
                });
                pos = afterLi;
                continue;
            }

            pos = next;
        }
    }

    private void ParseHtmlTable(ReadOnlySpan<char> tableHtml, int sourceOffset, int bqDepth, int? sourceLine)
    {
        List<TableRow> rows = [];
        List<TableAlignment> alignments = [];
        int pos = 0;

        while (pos < tableHtml.Length)
        {
            int rel = tableHtml[pos..].IndexOf('<');
            if (rel < 0)
            {
                break;
            }

            pos += rel;
            if (!HtmlTagScanner.TryReadTag(tableHtml, pos, out HtmlTagScanner.HtmlTagToken tok, out int next))
            {
                pos++;
                continue;
            }

            if (tok.Name.Equals("tr", StringComparison.OrdinalIgnoreCase)
                && tok.Kind == HtmlTagScanner.TagKind.Open
                && HtmlTagScanner.FindMatchingCloseTag(tableHtml, next, tok.Name, out int trInnerEnd, out int afterTr))
            {
                List<TableCell> cells = [];
                ReadOnlySpan<char> trHtml = tableHtml[next..trInnerEnd];
                int cPos = 0;
                int colIdx = 0;

                while (cPos < trHtml.Length)
                {
                    int cRel = trHtml[cPos..].IndexOf('<');
                    if (cRel < 0)
                    {
                        break;
                    }

                    cPos += cRel;
                    if (!HtmlTagScanner.TryReadTag(trHtml, cPos, out HtmlTagScanner.HtmlTagToken cTok, out int cNext))
                    {
                        cPos++;
                        continue;
                    }

                    bool isTh = cTok.Name.Equals("th", StringComparison.OrdinalIgnoreCase);
                    bool isTd = cTok.Name.Equals("td", StringComparison.OrdinalIgnoreCase);
                    if ((isTh || isTd)
                        && cTok.Kind == HtmlTagScanner.TagKind.Open
                        && HtmlTagScanner.FindMatchingCloseTag(trHtml, cNext, cTok.Name, out int cellInnerEnd, out int afterCell))
                    {
                        TableAlignment align = ParseTableAlign(cTok.Attributes);
                        while (alignments.Count <= colIdx)
                        {
                            alignments.Add(TableAlignment.Left);
                        }

                        if (align != TableAlignment.Left)
                        {
                            alignments[colIdx] = align;
                        }

                        int cMark = _arena.Begin();
                        bool hasC = false;
                        int cOff = sourceOffset;
                        TextStyle cellStyle = isTh ? MarkdownStyles.TableHeader : MarkdownStyles.Plain;
                        AppendInlineHtml(trHtml[cNext..cellInnerEnd], sourceOffset, cellStyle, linkTarget: null, ref cMark, ref hasC, ref cOff);
                        cells.Add(new TableCell { Spans = _arena.Commit(cMark) });
                        colIdx++;
                        cPos = afterCell;
                        continue;
                    }

                    cPos = cNext;
                }

                if (cells.Count > 0)
                {
                    rows.Add(new TableRow { Cells = cells });
                }

                pos = afterTr;
                continue;
            }

            pos = next;
        }

        if (rows.Count == 0)
        {
            return;
        }

        EnsureBlankSpacing(bqDepth, sourceOffset);
        _blocks.Add(new MarkdownBlock.Table
        {
            Rows = rows,
            Alignments = alignments,
            BlockquoteDepth = bqDepth,
            SourceOffset = sourceOffset,
            SourceLine = sourceLine,
        });
    }

    private void FlushInlineParagraph(
        ref int mark,
        ref bool hasInlineContent,
        int sourceOffset,
        int bqDepth,
        int? sourceLine,
        bool centered)
    {
        ReadOnlyMemory<StyledSpan> spans = _arena.Commit(mark);
        mark = _arena.Begin();
        if (!hasInlineContent || spans.IsEmpty)
        {
            hasInlineContent = false;
            return;
        }

        hasInlineContent = false;
        EnsureBlankSpacing(bqDepth, sourceOffset);
        _blocks.Add(new MarkdownBlock.StyledText
        {
            Spans = spans,
            BlockquoteDepth = bqDepth,
            ListMarkerWidth = 0,
            Centered = centered,
            SourceOffset = sourceOffset,
            SourceLine = sourceLine,
        });
    }

    private void AppendNormalizedInlineText(
        ReadOnlySpan<char> raw,
        int sourceOffset,
        TextStyle style,
        string? linkTarget,
        ref int mark,
        ref bool hasInlineContent,
        ref int inlineFirstOffset)
    {
        if (raw.IsEmpty)
        {
            return;
        }

        var sb = new StringBuilder(raw.Length);
        bool prevWs = !hasInlineContent;
        int i = 0;
        while (i < raw.Length)
        {
            char c = raw[i];
            if (c == '&' && HtmlEntityDecoder.TryDecode(raw[i..], out int consumed, out string decoded))
            {
                sb.Append(decoded);
                prevWs = decoded.Length > 0 && char.IsWhiteSpace(decoded[^1]);
                i += consumed;
                continue;
            }

            if (char.IsWhiteSpace(c))
            {
                if (!prevWs)
                {
                    sb.Append(' ');
                    prevWs = true;
                }

                i++;
                continue;
            }

            sb.Append(c);
            prevWs = false;
            i++;
        }

        if (sb.Length == 0 || (sb.Length == 1 && sb[0] == ' ' && !hasInlineContent))
        {
            return;
        }

        string text = sb.ToString();
        if (!hasInlineContent)
        {
            text = text.TrimStart();
            if (text.Length == 0)
            {
                return;
            }

            inlineFirstOffset = sourceOffset;
            hasInlineContent = true;
        }

        if (linkTarget is not null && !string.IsNullOrWhiteSpace(text))
        {
            _inlines.RegisterLink(text.Trim(), linkTarget);
        }

        _arena.Add(new StyledSpan(text, style, linkTarget, new SourceRange(sourceOffset, raw.Length)), ref mark);
    }

    private void EnsureBlankSpacing(int bqDepth, int sourceOffset)
    {
        if (_blocks.Count > 0 && _blocks[^1] is not MarkdownBlock.BlankLine)
        {
            _blocks.Add(new MarkdownBlock.BlankLine
            {
                BlockquoteDepth = bqDepth,
                SourceOffset = sourceOffset,
            });
        }
    }

    private static TextStyle ApplyInlineTagStyle(ReadOnlySpan<char> tagName, TextStyle current)
    {
        if (tagName.Equals("strong", StringComparison.OrdinalIgnoreCase) || tagName.Equals("b", StringComparison.OrdinalIgnoreCase))
        {
            return MergeInlineStyle(current, MarkdownStyles.Bold);
        }

        if (tagName.Equals("em", StringComparison.OrdinalIgnoreCase) || tagName.Equals("i", StringComparison.OrdinalIgnoreCase))
        {
            return MergeInlineStyle(current, MarkdownStyles.Italic);
        }

        if (tagName.Equals("code", StringComparison.OrdinalIgnoreCase))
        {
            return MergeInlineStyle(current, MarkdownStyles.InlineCode);
        }

        if (tagName.Equals("kbd", StringComparison.OrdinalIgnoreCase))
        {
            return MergeInlineStyle(current, KeycapStyle);
        }

        if (tagName.Equals("del", StringComparison.OrdinalIgnoreCase) || tagName.Equals("s", StringComparison.OrdinalIgnoreCase))
        {
            return MergeInlineStyle(current, MarkdownStyles.Strikethrough);
        }

        if (tagName.Equals("u", StringComparison.OrdinalIgnoreCase) || tagName.Equals("ins", StringComparison.OrdinalIgnoreCase))
        {
            return current.WithFlags(current.Flags | TextStyleFlags.Underline);
        }

        if (tagName.Equals("mark", StringComparison.OrdinalIgnoreCase))
        {
            return MarkHighlightStyle;
        }

        if (tagName.Equals("sub", StringComparison.OrdinalIgnoreCase) || tagName.Equals("sup", StringComparison.OrdinalIgnoreCase))
        {
            return current.WithForeground(ColorSlot.ForegroundSecondary);
        }

        return current;
    }

    private static TextStyle MergeInlineStyle(TextStyle current, TextStyle added)
    {
        ColorSlot fg = added.Foreground != ColorSlot.ForegroundPrimary ? added.Foreground : current.Foreground;
        ColorSlot? bg = added.Background ?? current.Background;
        return new TextStyle(fg, bg, current.Flags | added.Flags);
    }

    private static bool IsAlignCenter(ReadOnlySpan<char> attrs)
        => HtmlTagScanner.TryGetAttribute(attrs, "align", out string align)
            && align.Equals("center", StringComparison.OrdinalIgnoreCase);

    private static TableAlignment ParseTableAlign(ReadOnlySpan<char> attrs)
    {
        if (!HtmlTagScanner.TryGetAttribute(attrs, "align", out string align))
        {
            return TableAlignment.Left;
        }

        if (align.Equals("center", StringComparison.OrdinalIgnoreCase))
        {
            return TableAlignment.Center;
        }

        if (align.Equals("right", StringComparison.OrdinalIgnoreCase))
        {
            return TableAlignment.Right;
        }

        return TableAlignment.Left;
    }

    private static string ExtractFirstSrcsetUrl(string srcset)
    {
        int comma = srcset.IndexOf(',');
        string first = comma >= 0 ? srcset[..comma] : srcset;
        first = first.Trim();
        int space = first.IndexOfAny([' ', '\t']);
        return space >= 0 ? first[..space] : first;
    }

    private static int CountNewlines(ReadOnlySpan<char> span)
    {
        int count = 0;
        for (int i = 0; i < span.Length; i++)
        {
            if (span[i] == '\n')
            {
                count++;
            }
        }

        return count;
    }

    private static bool IsBlockContainer(ReadOnlySpan<char> name)
        => name.Equals("div", StringComparison.OrdinalIgnoreCase)
            || name.Equals("p", StringComparison.OrdinalIgnoreCase)
            || name.Equals("center", StringComparison.OrdinalIgnoreCase)
            || name.Equals("section", StringComparison.OrdinalIgnoreCase)
            || name.Equals("article", StringComparison.OrdinalIgnoreCase)
            || name.Equals("header", StringComparison.OrdinalIgnoreCase)
            || name.Equals("footer", StringComparison.OrdinalIgnoreCase)
            || name.Equals("figure", StringComparison.OrdinalIgnoreCase)
            || name.Equals("figcaption", StringComparison.OrdinalIgnoreCase)
            || name.Equals("main", StringComparison.OrdinalIgnoreCase);

    private static bool TryGetHeadingLevel(ReadOnlySpan<char> name, out byte level)
    {
        level = 0;
        if (name.Length == 2 && (name[0] is 'h' or 'H') && name[1] is >= '1' and <= '6')
        {
            level = (byte)(name[1] - '0');
            return true;
        }

        return false;
    }
}
