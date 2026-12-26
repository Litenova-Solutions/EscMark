using System.Text;
using EscMark.Html.Abstractions;
using EscMark.Html.Abstractions.Nodes;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Parsing.Html;

/// <summary>
/// Projects parsed <see cref="HtmlFragment"/> trees produced by <see cref="IHtmlParser"/> directly into native <see cref="MarkdownBlock"/> nodes.
/// </summary>
internal sealed class HtmlBlockProjector
{
    private readonly IHtmlParser _htmlParser;
    private readonly HtmlAttributeLookup _attributes;
    private readonly HtmlInlineStyleMapper _styles;
    private readonly HtmlMediaProjector _media;
    private readonly HtmlTableProjector _tables;
    private readonly ReadOnlyMemory<char> _sourceMem;
    private readonly MarkdownInlineParser _inlines;
    private readonly SpanSlabArena _arena;
    private readonly List<MarkdownBlock> _blocks;

    public HtmlBlockProjector(
        IHtmlParser htmlParser,
        HtmlInlineStyleMapper styles,
        ReadOnlyMemory<char> sourceMem,
        MarkdownInlineParser inlines,
        SpanSlabArena arena,
        List<MarkdownBlock> blocks)
    {
        _htmlParser = htmlParser;
        _styles = styles;
        _attributes = new HtmlAttributeLookup();
        _media = new HtmlMediaProjector(_attributes, _styles);
        _tables = new HtmlTableProjector(_attributes);
        _sourceMem = sourceMem;
        _inlines = inlines;
        _arena = arena;
        _blocks = blocks;
    }

    public void ProjectBlock(int sliceStart, int sliceLength, int bqDepth, int? sourceLine)
    {
        if (sliceLength <= 0)
        {
            return;
        }

        HtmlFragment fragment = _htmlParser.ParseFragment(_sourceMem.Slice(sliceStart, sliceLength));
        ProjectNodes(fragment.Nodes, sliceStart, bqDepth, sourceLine, sourceLine, centered: false, baseStyle: MarkdownStyles.Plain, linkTarget: null);
    }

    internal void AppendInlineNodes(
        IReadOnlyList<HtmlNode> nodes,
        int fragmentBaseOffset,
        TextStyle style,
        string? linkTarget,
        ref int mark,
        ref bool hasInlineContent,
        ref int inlineFirstOffset)
    {
        for (int i = 0; i < nodes.Count; i++)
        {
            HtmlNode node = nodes[i];
            int nodeOffset = fragmentBaseOffset + node.SourceOffset;

            if (node is HtmlNode.Text textNode)
            {
                AppendNormalizedInlineText(textNode.RawText.Span, nodeOffset, style, linkTarget, ref mark, ref hasInlineContent, ref inlineFirstOffset);
                continue;
            }

            if (node is not HtmlNode.Element elem)
            {
                continue;
            }

            if (elem.TagKind == HtmlTagKind.Br)
            {
                if (hasInlineContent)
                {
                    _arena.Add(new StyledSpan(" ", style, linkTarget), ref mark);
                }

                continue;
            }

            if (elem.TagKind == HtmlTagKind.Img)
            {
                _media.AppendInlineImageBadge(elem, nodeOffset, linkTarget, _inlines, _arena, ref mark, ref hasInlineContent, ref inlineFirstOffset);
                continue;
            }

            string? nextLink = linkTarget;
            TextStyle nextStyle = style;
            if (elem.TagKind == HtmlTagKind.A)
            {
                if (_attributes.TryGet(elem.Attributes, "href", out string href) && !string.IsNullOrWhiteSpace(href))
                {
                    nextLink = href.Trim();
                }

                nextStyle = _styles.MergeStyle(style, MarkdownStyles.LinkUrl);
            }
            else
            {
                nextStyle = _styles.ApplyInlineStyle(elem.TagKind, style);
            }

            if (elem.Children.Count > 0)
            {
                AppendInlineNodes(elem.Children, fragmentBaseOffset, nextStyle, nextLink, ref mark, ref hasInlineContent, ref inlineFirstOffset);
            }
        }
    }

    private void ProjectNodes(
        IReadOnlyList<HtmlNode> nodes,
        int fragmentBaseOffset,
        int bqDepth,
        int? fragmentBaseLine,
        int? containerLine,
        bool centered,
        TextStyle baseStyle,
        string? linkTarget)
    {
        int mark = _arena.Begin();
        bool hasInlineContent = false;
        int inlineFirstOffset = fragmentBaseOffset;
        int? inlineFirstLine = containerLine;

        if (_media.TryCreateImageStrip(nodes, fragmentBaseOffset, bqDepth, containerLine ?? fragmentBaseLine, centered, linkTarget, _inlines) is { } strip)
        {
            EnsureBlankSpacing(bqDepth, strip.SourceOffset);
            _blocks.Add(strip);
            return;
        }

        for (int i = 0; i < nodes.Count; i++)
        {
            HtmlNode node = nodes[i];
            int nodeOffset = fragmentBaseOffset + node.SourceOffset;
            int? nodeLine = fragmentBaseLine is { } baseLine ? baseLine + node.SourceLineOffset : null;

            if (node is HtmlNode.Text textNode)
            {
                bool hadInline = hasInlineContent;
                AppendNormalizedInlineText(textNode.RawText.Span, nodeOffset, baseStyle, linkTarget, ref mark, ref hasInlineContent, ref inlineFirstOffset);
                if (!hadInline && hasInlineContent)
                {
                    inlineFirstLine ??= nodeLine;
                }

                continue;
            }

            if (node is not HtmlNode.Element elem)
            {
                continue;
            }

            switch (elem.TagKind)
            {
                case HtmlTagKind.Br:
                    FlushInlineParagraph(ref mark, ref hasInlineContent, inlineFirstOffset, bqDepth, inlineFirstLine ?? nodeLine, centered);
                    inlineFirstLine = null;
                    break;

                case HtmlTagKind.Hr:
                    FlushInlineParagraph(ref mark, ref hasInlineContent, inlineFirstOffset, bqDepth, inlineFirstLine ?? nodeLine, centered);
                    inlineFirstLine = null;
                    EnsureBlankSpacing(bqDepth, nodeOffset);
                    _blocks.Add(new MarkdownBlock.HorizontalRule
                    {
                        BlockquoteDepth = bqDepth,
                        SourceOffset = nodeOffset,
                        SourceLine = nodeLine,
                    });
                    break;

                case HtmlTagKind.Picture:
                    FlushInlineParagraph(ref mark, ref hasInlineContent, inlineFirstOffset, bqDepth, inlineFirstLine ?? nodeLine, centered);
                    inlineFirstLine = null;
                    if (_media.ProjectPicture(elem, nodeOffset, bqDepth, nodeLine, centered, linkTarget) is { } pic)
                    {
                        EnsureBlankSpacing(bqDepth, nodeOffset);
                        _blocks.Add(pic);
                    }

                    break;

                case HtmlTagKind.Img:
                    if (_media.TryCreateStandaloneImage(elem, nodeOffset, bqDepth, nodeLine, centered, linkTarget, hasInlineContent) is { } img)
                    {
                        EnsureBlankSpacing(bqDepth, nodeOffset);
                        _blocks.Add(img);
                    }
                    else
                    {
                        bool hadInline = hasInlineContent;
                        _media.AppendInlineImageBadge(elem, nodeOffset, linkTarget, _inlines, _arena, ref mark, ref hasInlineContent, ref inlineFirstOffset);
                        if (!hadInline && hasInlineContent)
                        {
                            inlineFirstLine ??= nodeLine;
                        }
                    }

                    break;

                case HtmlTagKind.Table:
                    FlushInlineParagraph(ref mark, ref hasInlineContent, inlineFirstOffset, bqDepth, inlineFirstLine ?? nodeLine, centered);
                    inlineFirstLine = null;
                    if (_tables.ProjectTable(elem, fragmentBaseOffset, nodeOffset, bqDepth, nodeLine, _arena, this) is { } table)
                    {
                        EnsureBlankSpacing(bqDepth, nodeOffset);
                        _blocks.Add(table);
                    }

                    break;

                case HtmlTagKind.Details:
                    FlushInlineParagraph(ref mark, ref hasInlineContent, inlineFirstOffset, bqDepth, inlineFirstLine ?? nodeLine, centered);
                    inlineFirstLine = null;
                    ProjectNodes(elem.Children, fragmentBaseOffset, bqDepth, fragmentBaseLine, nodeLine, centered, baseStyle, linkTarget);
                    break;

                case HtmlTagKind.Summary:
                    FlushInlineParagraph(ref mark, ref hasInlineContent, inlineFirstOffset, bqDepth, inlineFirstLine ?? nodeLine, centered);
                    inlineFirstLine = null;
                    EmitSummaryBlock(elem, fragmentBaseOffset, nodeOffset, bqDepth, nodeLine, centered);
                    break;

                case >= HtmlTagKind.H1 and <= HtmlTagKind.H6:
                    FlushInlineParagraph(ref mark, ref hasInlineContent, inlineFirstOffset, bqDepth, inlineFirstLine ?? nodeLine, centered);
                    inlineFirstLine = null;
                    byte level = (byte)((elem.TagKind - HtmlTagKind.H1) + 1);
                    bool headingCentered = centered || _attributes.IsAlignCenter(elem.Attributes);
                    EmitHeadingBlock(elem, fragmentBaseOffset, nodeOffset, level, bqDepth, nodeLine, headingCentered);
                    break;

                case HtmlTagKind.Ul or HtmlTagKind.Ol:
                    FlushInlineParagraph(ref mark, ref hasInlineContent, inlineFirstOffset, bqDepth, inlineFirstLine ?? nodeLine, centered);
                    inlineFirstLine = null;
                    ProjectList(elem, fragmentBaseOffset, nodeOffset, bqDepth, fragmentBaseLine, isOrdered: elem.TagKind == HtmlTagKind.Ol);
                    break;

                case HtmlTagKind.Blockquote:
                    FlushInlineParagraph(ref mark, ref hasInlineContent, inlineFirstOffset, bqDepth, inlineFirstLine ?? nodeLine, centered);
                    inlineFirstLine = null;
                    ProjectNodes(elem.Children, fragmentBaseOffset, bqDepth + 1, fragmentBaseLine, nodeLine, centered, baseStyle, linkTarget);
                    break;

                case HtmlTagKind.Div or HtmlTagKind.P or HtmlTagKind.Center or HtmlTagKind.Section or HtmlTagKind.Article
                    or HtmlTagKind.Header or HtmlTagKind.Footer or HtmlTagKind.Figure or HtmlTagKind.Figcaption or HtmlTagKind.Main:
                    FlushInlineParagraph(ref mark, ref hasInlineContent, inlineFirstOffset, bqDepth, inlineFirstLine ?? nodeLine, centered);
                    inlineFirstLine = null;
                    bool childCentered = centered || elem.TagKind == HtmlTagKind.Center || _attributes.IsAlignCenter(elem.Attributes);
                    ProjectNodes(elem.Children, fragmentBaseOffset, bqDepth, fragmentBaseLine, nodeLine, childCentered, baseStyle, linkTarget);
                    break;

                case HtmlTagKind.A:
                {
                    bool hadInline = hasInlineContent;
                    string? href = _attributes.TryGet(elem.Attributes, "href", out string h) && !string.IsNullOrWhiteSpace(h)
                        ? h.Trim()
                        : linkTarget;
                    AppendInlineNodes(elem.Children, fragmentBaseOffset, _styles.MergeStyle(baseStyle, MarkdownStyles.LinkUrl), href, ref mark, ref hasInlineContent, ref inlineFirstOffset);
                    if (!hadInline && hasInlineContent)
                    {
                        inlineFirstLine ??= nodeLine;
                    }

                    break;
                }

                default:
                    if (elem.Children.Count > 0)
                    {
                        bool hadInline = hasInlineContent;
                        TextStyle childStyle = _styles.ApplyInlineStyle(elem.TagKind, baseStyle);
                        AppendInlineNodes(elem.Children, fragmentBaseOffset, childStyle, linkTarget, ref mark, ref hasInlineContent, ref inlineFirstOffset);
                        if (!hadInline && hasInlineContent)
                        {
                            inlineFirstLine ??= nodeLine;
                        }
                    }

                    break;
            }
        }

        FlushInlineParagraph(ref mark, ref hasInlineContent, inlineFirstOffset, bqDepth, inlineFirstLine ?? containerLine, centered);
    }

    private void EmitSummaryBlock(HtmlNode.Element summary, int fragmentBaseOffset, int sourceOffset, int bqDepth, int? sourceLine, bool centered)
    {
        EnsureBlankSpacing(bqDepth, sourceOffset);
        int mark = _arena.Begin();
        _arena.Add(new StyledSpan("▾ ", _styles.DisclosureChevronStyle), ref mark);
        bool hasContent = true;
        int firstOff = sourceOffset;
        AppendInlineNodes(summary.Children, fragmentBaseOffset, _styles.DisclosureTitleStyle, linkTarget: null, ref mark, ref hasContent, ref firstOff);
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

    private void EmitHeadingBlock(HtmlNode.Element heading, int fragmentBaseOffset, int sourceOffset, byte level, int bqDepth, int? sourceLine, bool centered)
    {
        EnsureBlankSpacing(bqDepth, sourceOffset);
        int mark = _arena.Begin();
        bool hasContent = false;
        int firstOff = sourceOffset;
        AppendInlineNodes(heading.Children, fragmentBaseOffset, MarkdownStyles.ForHeadingLevel(level), linkTarget: null, ref mark, ref hasContent, ref firstOff);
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

    private void ProjectList(HtmlNode.Element list, int fragmentBaseOffset, int baseOffset, int bqDepth, int? fragmentBaseLine, bool isOrdered)
    {
        EnsureBlankSpacing(bqDepth, baseOffset);
        int ordinal = 1;
        for (int i = 0; i < list.Children.Count; i++)
        {
            if (list.Children[i] is not HtmlNode.Element item || item.TagKind != HtmlTagKind.Li)
            {
                continue;
            }

            string bullet = isOrdered ? $"{ordinal++}. " : "• ";
            int mark = _arena.Begin();
            _arena.Add(new StyledSpan(bullet, MarkdownStyles.ListMarker), ref mark);
            bool hasContent = false;
            int itemOffset = fragmentBaseOffset + item.SourceOffset;
            int? itemLine = fragmentBaseLine is { } baseLine ? baseLine + item.SourceLineOffset : null;
            AppendInlineNodes(item.Children, fragmentBaseOffset, MarkdownStyles.Plain, linkTarget: null, ref mark, ref hasContent, ref itemOffset);
            _blocks.Add(new MarkdownBlock.StyledText
            {
                Spans = _arena.Commit(mark),
                BlockquoteDepth = bqDepth,
                ListMarkerWidth = bullet.Length,
                SourceOffset = fragmentBaseOffset + item.SourceOffset,
                SourceLine = itemLine,
            });
        }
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
            if (c == '&' && _htmlParser.Entities.TryDecode(raw[i..], out int consumed, out string decoded))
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
}
