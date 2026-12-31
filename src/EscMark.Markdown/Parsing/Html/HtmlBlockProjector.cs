using System.Text;
using EscMark.Html.Abstractions;
using EscMark.Html.Abstractions.Nodes;
using EscMark.Markdown.Abstractions.Layout.Regions;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Parsing.Extensions;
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
    private readonly Func<DetailsSectionId> _allocateDetailsId;
    private readonly CodeBlockParser? _codeBlocks;

    public HtmlBlockProjector(
        IHtmlParser htmlParser,
        HtmlInlineStyleMapper styles,
        ReadOnlyMemory<char> sourceMem,
        MarkdownInlineParser inlines,
        SpanSlabArena arena,
        List<MarkdownBlock> blocks,
        Func<DetailsSectionId> allocateDetailsId,
        CodeBlockParser? codeBlocks = null)
    {
        _htmlParser = htmlParser;
        _styles = styles;
        _attributes = new HtmlAttributeLookup();
        _media = new HtmlMediaProjector(_attributes, _styles);
        _tables = new HtmlTableProjector(_attributes, _media);
        _sourceMem = sourceMem;
        _inlines = inlines;
        _arena = arena;
        _blocks = blocks;
        _allocateDetailsId = allocateDetailsId;
        _codeBlocks = codeBlocks;
    }

    public void ProjectBlock(int sliceStart, int sliceLength, int bqDepth, int? sourceLine)
    {
        if (sliceLength <= 0)
        {
            return;
        }

        HtmlFragment fragment = _htmlParser.ParseFragment(_sourceMem.Slice(sliceStart, sliceLength));
        ProjectNodes(fragment.Nodes, sliceStart, bqDepth, sourceLine, sourceLine, TextAlignment.Left, MarkdownStyles.Plain, linkTarget: null, listMarkerWidth: 0);
    }

    internal void AppendInlineNodes(
        IReadOnlyList<HtmlNode> nodes,
        int fragmentBaseOffset,
        TextStyle style,
        string? linkTarget,
        ref int mark,
        ref bool hasInlineContent,
        ref int inlineFirstOffset,
        List<InlineImageEntry>? inlineImages = null)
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
                _media.AppendInlineImageBadge(elem, nodeOffset, linkTarget, _inlines, _arena, ref mark, ref hasInlineContent, ref inlineFirstOffset, inlineImages);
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
                AppendInlineNodes(elem.Children, fragmentBaseOffset, nextStyle, nextLink, ref mark, ref hasInlineContent, ref inlineFirstOffset, inlineImages);
            }
        }
    }

    private void ProjectNodes(
        IReadOnlyList<HtmlNode> nodes,
        int fragmentBaseOffset,
        int bqDepth,
        int? fragmentBaseLine,
        int? containerLine,
        TextAlignment alignment,
        TextStyle baseStyle,
        string? linkTarget,
        int listMarkerWidth)
    {
        int mark = _arena.Begin();
        bool hasInlineContent = false;
        int inlineFirstOffset = fragmentBaseOffset;
        int? inlineFirstLine = containerLine;
        List<InlineImageEntry> inlineImages = [];

        bool centered = alignment == TextAlignment.Center;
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
                    FlushInlineParagraph(ref mark, ref hasInlineContent, inlineImages, inlineFirstOffset, bqDepth, inlineFirstLine ?? nodeLine, alignment, listMarkerWidth);
                    inlineFirstLine = null;
                    break;

                case HtmlTagKind.Hr:
                    FlushInlineParagraph(ref mark, ref hasInlineContent, inlineImages, inlineFirstOffset, bqDepth, inlineFirstLine ?? nodeLine, alignment, listMarkerWidth);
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
                    FlushInlineParagraph(ref mark, ref hasInlineContent, inlineImages, inlineFirstOffset, bqDepth, inlineFirstLine ?? nodeLine, alignment, listMarkerWidth);
                    inlineFirstLine = null;
                    if (_media.ProjectPicture(elem, nodeOffset, bqDepth, nodeLine, alignment, linkTarget) is { } pic)
                    {
                        EnsureBlankSpacing(bqDepth, nodeOffset);
                        _blocks.Add(pic);
                    }

                    break;

                case HtmlTagKind.Img:
                    if (_media.TryCreateStandaloneImage(elem, nodeOffset, bqDepth, nodeLine, alignment, linkTarget, hasInlineContent) is { } img)
                    {
                        EnsureBlankSpacing(bqDepth, nodeOffset);
                        _blocks.Add(img);
                    }
                    else
                    {
                        bool hadInline = hasInlineContent;
                        _media.AppendInlineImageBadge(elem, nodeOffset, linkTarget, _inlines, _arena, ref mark, ref hasInlineContent, ref inlineFirstOffset, inlineImages);
                        if (!hadInline && hasInlineContent)
                        {
                            inlineFirstLine ??= nodeLine;
                        }
                    }

                    break;

                case HtmlTagKind.Pre:
                    FlushInlineParagraph(ref mark, ref hasInlineContent, inlineImages, inlineFirstOffset, bqDepth, inlineFirstLine ?? nodeLine, alignment, listMarkerWidth);
                    inlineFirstLine = null;
                    EmitPreCodeBlock(elem, nodeOffset, bqDepth, nodeLine);
                    break;

                case HtmlTagKind.Table:
                    FlushInlineParagraph(ref mark, ref hasInlineContent, inlineImages, inlineFirstOffset, bqDepth, inlineFirstLine ?? nodeLine, alignment, listMarkerWidth);
                    inlineFirstLine = null;
                    List<MarkdownBlock> tableBlocks = [];
                    if (_tables.ProjectTableBlocks(elem, fragmentBaseOffset, nodeOffset, bqDepth, nodeLine, _arena, this, tableBlocks))
                    {
                        EnsureBlankSpacing(bqDepth, nodeOffset);
                        _blocks.AddRange(tableBlocks);
                    }

                    break;

                case HtmlTagKind.Details:
                    FlushInlineParagraph(ref mark, ref hasInlineContent, inlineImages, inlineFirstOffset, bqDepth, inlineFirstLine ?? nodeLine, alignment, listMarkerWidth);
                    inlineFirstLine = null;
                    EmitDetailsBlock(elem, fragmentBaseOffset, nodeOffset, bqDepth, fragmentBaseLine, nodeLine, alignment);
                    break;

                case HtmlTagKind.Summary:
                    FlushInlineParagraph(ref mark, ref hasInlineContent, inlineImages, inlineFirstOffset, bqDepth, inlineFirstLine ?? nodeLine, alignment, listMarkerWidth);
                    inlineFirstLine = null;
                    EmitSummaryBlock(elem, fragmentBaseOffset, nodeOffset, bqDepth, nodeLine, alignment);
                    break;

                case >= HtmlTagKind.H1 and <= HtmlTagKind.H6:
                    FlushInlineParagraph(ref mark, ref hasInlineContent, inlineImages, inlineFirstOffset, bqDepth, inlineFirstLine ?? nodeLine, alignment, listMarkerWidth);
                    inlineFirstLine = null;
                    byte level = (byte)((elem.TagKind - HtmlTagKind.H1) + 1);
                    TextAlignment headingAlign = _attributes.ParseTextAlignment(elem.Attributes, alignment);
                    EmitHeadingBlock(elem, fragmentBaseOffset, nodeOffset, level, bqDepth, nodeLine, headingAlign);
                    break;

                case HtmlTagKind.Ul or HtmlTagKind.Ol:
                    FlushInlineParagraph(ref mark, ref hasInlineContent, inlineImages, inlineFirstOffset, bqDepth, inlineFirstLine ?? nodeLine, alignment, listMarkerWidth);
                    inlineFirstLine = null;
                    ProjectList(elem, fragmentBaseOffset, nodeOffset, bqDepth, fragmentBaseLine, isOrdered: elem.TagKind == HtmlTagKind.Ol);
                    break;

                case HtmlTagKind.Dl:
                    FlushInlineParagraph(ref mark, ref hasInlineContent, inlineImages, inlineFirstOffset, bqDepth, inlineFirstLine ?? nodeLine, alignment, listMarkerWidth);
                    inlineFirstLine = null;
                    ProjectDefinitionList(elem, fragmentBaseOffset, bqDepth, fragmentBaseLine);
                    break;

                case HtmlTagKind.Blockquote:
                    FlushInlineParagraph(ref mark, ref hasInlineContent, inlineImages, inlineFirstOffset, bqDepth, inlineFirstLine ?? nodeLine, alignment, listMarkerWidth);
                    inlineFirstLine = null;
                    ProjectNodes(elem.Children, fragmentBaseOffset, bqDepth + 1, fragmentBaseLine, nodeLine, alignment, baseStyle, linkTarget, listMarkerWidth: 0);
                    break;

                case HtmlTagKind.Figcaption:
                    FlushInlineParagraph(ref mark, ref hasInlineContent, inlineImages, inlineFirstOffset, bqDepth, inlineFirstLine ?? nodeLine, alignment, listMarkerWidth);
                    inlineFirstLine = null;
                    ProjectNodes(elem.Children, fragmentBaseOffset, bqDepth, fragmentBaseLine, nodeLine, TextAlignment.Center, MarkdownStyles.ImageAlt, linkTarget, listMarkerWidth: 0);
                    break;

                case HtmlTagKind.Div or HtmlTagKind.P or HtmlTagKind.Center or HtmlTagKind.Section or HtmlTagKind.Article
                    or HtmlTagKind.Header or HtmlTagKind.Footer or HtmlTagKind.Figure or HtmlTagKind.Main:
                    FlushInlineParagraph(ref mark, ref hasInlineContent, inlineImages, inlineFirstOffset, bqDepth, inlineFirstLine ?? nodeLine, alignment, listMarkerWidth);
                    inlineFirstLine = null;
                    TextAlignment childAlign = elem.TagKind == HtmlTagKind.Center
                        ? TextAlignment.Center
                        : _attributes.ParseTextAlignment(elem.Attributes, alignment);
                    ProjectNodes(elem.Children, fragmentBaseOffset, bqDepth, fragmentBaseLine, nodeLine, childAlign, baseStyle, linkTarget, listMarkerWidth: 0);
                    break;

                case HtmlTagKind.A:
                {
                    string? href = _attributes.TryGet(elem.Attributes, "href", out string h) && !string.IsNullOrWhiteSpace(h)
                        ? h.Trim()
                        : linkTarget;
                    if (!hasInlineContent && TryExtractSingleLinkedMedia(elem, nodeOffset, bqDepth, nodeLine, alignment, href, out MarkdownBlock.Image? linkedImg) && linkedImg is not null)
                    {
                        EnsureBlankSpacing(bqDepth, nodeOffset);
                        _blocks.Add(linkedImg);
                        break;
                    }

                    bool hadInline = hasInlineContent;
                    AppendInlineNodes(elem.Children, fragmentBaseOffset, _styles.MergeStyle(baseStyle, MarkdownStyles.LinkUrl), href, ref mark, ref hasInlineContent, ref inlineFirstOffset, inlineImages);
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
                        AppendInlineNodes(elem.Children, fragmentBaseOffset, childStyle, linkTarget, ref mark, ref hasInlineContent, ref inlineFirstOffset, inlineImages);
                        if (!hadInline && hasInlineContent)
                        {
                            inlineFirstLine ??= nodeLine;
                        }
                    }

                    break;
            }
        }

        FlushInlineParagraph(ref mark, ref hasInlineContent, inlineImages, inlineFirstOffset, bqDepth, inlineFirstLine ?? containerLine, alignment, listMarkerWidth);
    }

    private bool TryExtractSingleLinkedMedia(
        HtmlNode.Element anchor,
        int sourceOffset,
        int bqDepth,
        int? sourceLine,
        TextAlignment alignment,
        string? href,
        out MarkdownBlock.Image? image)
    {
        image = null;
        HtmlNode.Element? soleMedia = null;
        for (int i = 0; i < anchor.Children.Count; i++)
        {
            HtmlNode child = anchor.Children[i];
            if (child is HtmlNode.Comment || (child is HtmlNode.Text t && t.RawText.Span.IsWhiteSpace()))
            {
                continue;
            }

            if (child is HtmlNode.Element elem && elem.TagKind is HtmlTagKind.Picture or HtmlTagKind.Img && soleMedia is null)
            {
                soleMedia = elem;
                continue;
            }

            return false;
        }

        if (soleMedia is null)
        {
            return false;
        }

        image = soleMedia.TagKind == HtmlTagKind.Picture
            ? _media.ProjectPicture(soleMedia, sourceOffset, bqDepth, sourceLine, alignment, href)
            : _media.TryCreateStandaloneImage(soleMedia, sourceOffset, bqDepth, sourceLine, alignment, href, hasInlineContent: false);

        if (image is not null && !string.IsNullOrWhiteSpace(href))
        {
            string label = !string.IsNullOrWhiteSpace(image.AltText) ? image.AltText : UrlHumanizer.Humanize(href);
            _inlines.RegisterLink(label, href);
        }

        return image is not null;
    }

    private void EmitPreCodeBlock(HtmlNode.Element pre, int sourceOffset, int bqDepth, int? sourceLine)
    {
        string info = string.Empty;
        StringBuilder sb = new();

        for (int i = 0; i < pre.Children.Count; i++)
        {
            HtmlNode child = pre.Children[i];
            if (child is HtmlNode.Element codeElem && codeElem.TagKind == HtmlTagKind.Code)
            {
                if (_attributes.TryGet(codeElem.Attributes, "class", out string cls))
                {
                    info = ExtractLanguageFromClass(cls);
                }

                CollectRawText(codeElem.Children, sb);
            }
            else if (child is HtmlNode.Text t)
            {
                sb.Append(_htmlParser.Entities.Decode(t.RawText.Span));
            }
            else if (child is HtmlNode.Element e)
            {
                CollectRawText(e.Children, sb);
            }
        }

        string rawCode = sb.ToString().Trim('\r', '\n');
        EnsureBlankSpacing(bqDepth, sourceOffset);

        if (_codeBlocks is not null)
        {
            List<MarkdownBlockScanner.LineInfo> codeLines = MarkdownBlockScanner.SplitLineBounds(rawCode.AsSpan(), includeTrailingEmpty: false);
            (int Start, int Length)[] slices = new (int, int)[codeLines.Count];
            for (int i = 0; i < codeLines.Count; i++)
            {
                slices[i] = (codeLines[i].Start, codeLines[i].Length);
            }

            _blocks.Add(_codeBlocks.ParseFromSlices(rawCode, slices, info, _arena, bqDepth, sourceOffset, sourceLine ?? 1));
            return;
        }

        _blocks.Add(new MarkdownBlock.CodeFence
        {
            LanguageLabel = info,
            RawCode = rawCode,
            Lines = ReadOnlyMemory<StyledTextRow>.Empty,
            BlockquoteDepth = bqDepth,
            SourceOffset = sourceOffset,
            SourceLine = sourceLine,
        });
    }

    private void CollectRawText(IReadOnlyList<HtmlNode> nodes, StringBuilder sb)
    {
        for (int i = 0; i < nodes.Count; i++)
        {
            if (nodes[i] is HtmlNode.Text t)
            {
                sb.Append(_htmlParser.Entities.Decode(t.RawText.Span));
            }
            else if (nodes[i] is HtmlNode.Element e)
            {
                if (e.TagKind == HtmlTagKind.Br)
                {
                    sb.Append('\n');
                }
                else
                {
                    CollectRawText(e.Children, sb);
                }
            }
        }
    }

    private static string ExtractLanguageFromClass(string cls)
    {
        int idx = cls.IndexOf("language-", StringComparison.OrdinalIgnoreCase);
        if (idx < 0)
        {
            idx = cls.IndexOf("lang-", StringComparison.OrdinalIgnoreCase);
            if (idx < 0)
            {
                return string.Empty;
            }

            idx += 5;
        }
        else
        {
            idx += 9;
        }

        int end = idx;
        while (end < cls.Length && !char.IsWhiteSpace(cls[end]))
        {
            end++;
        }

        return end > idx ? cls[idx..end] : string.Empty;
    }

    private void EmitDetailsBlock(
        HtmlNode.Element details,
        int fragmentBaseOffset,
        int sourceOffset,
        int bqDepth,
        int? fragmentBaseLine,
        int? nodeLine,
        TextAlignment alignment)
    {
        bool isOpen = _attributes.HasAttribute(details.Attributes, "open");
        DetailsSectionId sectionId = _allocateDetailsId();

        HtmlNode.Element? summaryElem = null;
        List<HtmlNode> bodyNodes = new(details.Children.Count);
        for (int i = 0; i < details.Children.Count; i++)
        {
            if (summaryElem is null && details.Children[i] is HtmlNode.Element elem && elem.TagKind == HtmlTagKind.Summary)
            {
                summaryElem = elem;
                continue;
            }

            bodyNodes.Add(details.Children[i]);
        }

        int sumMark = _arena.Begin();
        List<InlineImageEntry> sumImages = [];
        if (summaryElem is not null)
        {
            bool hasSum = false;
            int sumOffset = fragmentBaseOffset + summaryElem.SourceOffset;
            AppendInlineNodes(summaryElem.Children, fragmentBaseOffset, _styles.DisclosureTitleStyle, linkTarget: null, ref sumMark, ref hasSum, ref sumOffset, sumImages);
        }

        ReadOnlyMemory<StyledSpan> summarySpans = _arena.Commit(sumMark);
        if (summarySpans.IsEmpty)
        {
            summarySpans = _arena.Single(new StyledSpan("Details", _styles.DisclosureTitleStyle));
        }

        EnsureBlankSpacing(bqDepth, sourceOffset);
        _blocks.Add(new MarkdownBlock.DetailsStart
        {
            Id = sectionId,
            SummarySpans = summarySpans,
            IsInitiallyOpen = isOpen,
            Alignment = alignment,
            InlineImages = sumImages.Count > 0 ? sumImages : [],
            BlockquoteDepth = bqDepth,
            SourceOffset = sourceOffset,
            SourceLine = nodeLine,
        });

        ProjectNodes(bodyNodes, fragmentBaseOffset, bqDepth, fragmentBaseLine, nodeLine, alignment, MarkdownStyles.Plain, linkTarget: null, listMarkerWidth: 0);

        _blocks.Add(new MarkdownBlock.DetailsEnd
        {
            Id = sectionId,
            BlockquoteDepth = bqDepth,
            SourceOffset = sourceOffset,
            SourceLine = nodeLine,
        });
    }

    private void EmitSummaryBlock(HtmlNode.Element summary, int fragmentBaseOffset, int sourceOffset, int bqDepth, int? sourceLine, TextAlignment alignment)
    {
        EnsureBlankSpacing(bqDepth, sourceOffset);
        int mark = _arena.Begin();
        _arena.Add(new StyledSpan("\u25BE ", _styles.DisclosureChevronStyle), ref mark);
        bool hasContent = true;
        int firstOff = sourceOffset;
        List<InlineImageEntry> inlineImages = [];
        AppendInlineNodes(summary.Children, fragmentBaseOffset, _styles.DisclosureTitleStyle, linkTarget: null, ref mark, ref hasContent, ref firstOff, inlineImages);
        _blocks.Add(new MarkdownBlock.StyledText
        {
            Spans = _arena.Commit(mark),
            BlockquoteDepth = bqDepth,
            ListMarkerWidth = 2,
            Centered = alignment == TextAlignment.Center,
            Alignment = alignment,
            InlineImages = inlineImages.Count > 0 ? inlineImages : [],
            SourceOffset = sourceOffset,
            SourceLine = sourceLine,
        });
    }

    private void EmitHeadingBlock(HtmlNode.Element heading, int fragmentBaseOffset, int sourceOffset, byte level, int bqDepth, int? sourceLine, TextAlignment alignment)
    {
        EnsureBlankSpacing(bqDepth, sourceOffset);
        int mark = _arena.Begin();
        bool hasContent = false;
        int firstOff = sourceOffset;
        List<InlineImageEntry> inlineImages = [];
        AppendInlineNodes(heading.Children, fragmentBaseOffset, MarkdownStyles.ForHeadingLevel(level), linkTarget: null, ref mark, ref hasContent, ref firstOff, inlineImages);
        ReadOnlyMemory<StyledSpan> spans = _arena.Commit(mark);
        if (spans.IsEmpty)
        {
            return;
        }

        _blocks.Add(new MarkdownBlock.Heading
        {
            Spans = spans,
            Level = level,
            Centered = alignment == TextAlignment.Center,
            Alignment = alignment,
            InlineImages = inlineImages.Count > 0 ? inlineImages : [],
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

            string bullet = isOrdered ? $"{ordinal++}. " : "\u2022 ";
            int mark = _arena.Begin();
            _arena.Add(new StyledSpan(bullet, MarkdownStyles.ListMarker), ref mark);
            bool hasContent = false;
            int itemOffset = fragmentBaseOffset + item.SourceOffset;
            int? itemLine = fragmentBaseLine is { } baseLine ? baseLine + item.SourceLineOffset : null;
            List<InlineImageEntry> inlineImages = [];
            AppendInlineNodes(item.Children, fragmentBaseOffset, MarkdownStyles.Plain, linkTarget: null, ref mark, ref hasContent, ref itemOffset, inlineImages);
            _blocks.Add(new MarkdownBlock.StyledText
            {
                Spans = _arena.Commit(mark),
                BlockquoteDepth = bqDepth,
                ListMarkerWidth = bullet.Length,
                InlineImages = inlineImages.Count > 0 ? inlineImages : [],
                SourceOffset = fragmentBaseOffset + item.SourceOffset,
                SourceLine = itemLine,
            });
        }
    }

    private void ProjectDefinitionList(HtmlNode.Element dl, int fragmentBaseOffset, int bqDepth, int? fragmentBaseLine)
    {
        for (int i = 0; i < dl.Children.Count; i++)
        {
            if (dl.Children[i] is not HtmlNode.Element elem)
            {
                continue;
            }

            int itemOffset = fragmentBaseOffset + elem.SourceOffset;
            int? itemLine = fragmentBaseLine is { } baseLine ? baseLine + elem.SourceLineOffset : null;

            if (elem.TagKind == HtmlTagKind.Dt)
            {
                EnsureBlankSpacing(bqDepth, itemOffset);
                int mark = _arena.Begin();
                bool hasContent = false;
                List<InlineImageEntry> inlineImages = [];
                AppendInlineNodes(elem.Children, fragmentBaseOffset, MarkdownStyles.Bold, linkTarget: null, ref mark, ref hasContent, ref itemOffset, inlineImages);
                if (hasContent)
                {
                    _blocks.Add(new MarkdownBlock.StyledText
                    {
                        Spans = _arena.Commit(mark),
                        BlockquoteDepth = bqDepth,
                        ListMarkerWidth = 0,
                        InlineImages = inlineImages.Count > 0 ? inlineImages : [],
                        SourceOffset = itemOffset,
                        SourceLine = itemLine,
                    });
                }
            }
            else if (elem.TagKind == HtmlTagKind.Dd)
            {
                int mark = _arena.Begin();
                _arena.Add(new StyledSpan("  ", MarkdownStyles.NonSelectablePadding), ref mark);
                bool hasContent = false;
                List<InlineImageEntry> inlineImages = [];
                AppendInlineNodes(elem.Children, fragmentBaseOffset, MarkdownStyles.Plain, linkTarget: null, ref mark, ref hasContent, ref itemOffset, inlineImages);
                if (hasContent)
                {
                    _blocks.Add(new MarkdownBlock.StyledText
                    {
                        Spans = _arena.Commit(mark),
                        BlockquoteDepth = bqDepth,
                        ListMarkerWidth = 2,
                        InlineImages = inlineImages.Count > 0 ? inlineImages : [],
                        SourceOffset = itemOffset,
                        SourceLine = itemLine,
                    });
                }
            }
        }
    }

    private void FlushInlineParagraph(
        ref int mark,
        ref bool hasInlineContent,
        List<InlineImageEntry> inlineImages,
        int sourceOffset,
        int bqDepth,
        int? sourceLine,
        TextAlignment alignment,
        int listMarkerWidth)
    {
        ReadOnlyMemory<StyledSpan> spans = _arena.Commit(mark);
        mark = _arena.Begin();
        if (!hasInlineContent || spans.IsEmpty)
        {
            hasInlineContent = false;
            inlineImages.Clear();
            return;
        }

        IReadOnlyList<InlineImageEntry> captured = inlineImages.Count > 0 ? [.. inlineImages] : [];
        inlineImages.Clear();
        hasInlineContent = false;
        EnsureBlankSpacing(bqDepth, sourceOffset);
        _blocks.Add(new MarkdownBlock.StyledText
        {
            Spans = spans,
            BlockquoteDepth = bqDepth,
            ListMarkerWidth = listMarkerWidth,
            Centered = alignment == TextAlignment.Center,
            Alignment = alignment,
            InlineImages = captured,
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
