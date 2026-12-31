using EscMark.Html.Abstractions.Nodes;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Parsing.Extensions;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Parsing.Html;

/// <summary>
/// Projects parsed HTML <c>&lt;table&gt;</c> elements into native <see cref="MarkdownBlock.Table"/> blocks
/// or <see cref="MarkdownBlock.ImageStrip"/> grids for image-only layout tables.
/// </summary>
internal sealed class HtmlTableProjector
{
    private readonly HtmlAttributeLookup _attributes;
    private readonly HtmlMediaProjector _media;

    public HtmlTableProjector(HtmlAttributeLookup attributes, HtmlMediaProjector media)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        ArgumentNullException.ThrowIfNull(media);
        _attributes = attributes;
        _media = media;
    }

    public bool ProjectTableBlocks(
        HtmlNode.Element table,
        int fragmentBaseOffset,
        int sourceOffset,
        int bqDepth,
        int? sourceLine,
        SpanSlabArena arena,
        HtmlBlockProjector projector,
        List<MarkdownBlock> destination)
    {
        List<HtmlNode.Element> trElements = [];
        HtmlNode.Element? captionElement = null;
        CollectTrElements(table.Children, trElements, ref captionElement);

        if (trElements.Count == 0)
        {
            return false;
        }

        if (captionElement is not null)
        {
            int cMark = arena.Begin();
            bool hasCap = false;
            int capOffset = fragmentBaseOffset + captionElement.SourceOffset;
            projector.AppendInlineNodes(captionElement.Children, fragmentBaseOffset, MarkdownStyles.ImageAlt, linkTarget: null, ref cMark, ref hasCap, ref capOffset);
            ReadOnlyMemory<StyledSpan> capSpans = arena.Commit(cMark);
            if (hasCap && !capSpans.IsEmpty)
            {
                destination.Add(new MarkdownBlock.StyledText
                {
                    Spans = capSpans,
                    ListMarkerWidth = 0,
                    Centered = true,
                    Alignment = TextAlignment.Center,
                    BlockquoteDepth = bqDepth,
                    SourceOffset = capOffset,
                    SourceLine = sourceLine,
                });
            }
        }

        // Check if every row is an image-only layout row (for example 50%/50% screenshot grids).
        List<MarkdownBlock.ImageStrip> imageStrips = [];
        bool allImageRows = true;
        for (int r = 0; r < trElements.Count; r++)
        {
            if (TryBuildImageStripFromRow(trElements[r], fragmentBaseOffset, bqDepth, sourceLine) is { } strip)
            {
                imageStrips.Add(strip);
            }
            else
            {
                allImageRows = false;
                break;
            }
        }

        if (allImageRows && imageStrips.Count > 0)
        {
            for (int i = 0; i < imageStrips.Count; i++)
            {
                if (i > 0)
                {
                    destination.Add(new MarkdownBlock.BlankLine
                    {
                        BlockquoteDepth = bqDepth,
                        SourceOffset = imageStrips[i].SourceOffset,
                    });
                }

                destination.Add(imageStrips[i]);
            }

            return true;
        }

        List<TableRow> rows = [];
        List<TableAlignment> alignments = [];

        for (int r = 0; r < trElements.Count; r++)
        {
            HtmlNode.Element tr = trElements[r];
            List<TableCell> cells = [];
            int colIdx = 0;

            for (int c = 0; c < tr.Children.Count; c++)
            {
                if (tr.Children[c] is not HtmlNode.Element cellElem)
                {
                    continue;
                }

                bool isTh = cellElem.TagKind == HtmlTagKind.Th;
                bool isTd = cellElem.TagKind == HtmlTagKind.Td;
                if (!isTh && !isTd)
                {
                    continue;
                }

                TableAlignment align = _attributes.ParseTableAlignment(cellElem.Attributes);
                int colSpan = _attributes.TryGetIntAttribute(cellElem.Attributes, "colspan", out int cs) && cs > 0 ? cs : 1;
                for (int s = 0; s < colSpan; s++)
                {
                    while (alignments.Count <= colIdx + s)
                    {
                        alignments.Add(TableAlignment.Left);
                    }

                    if (align != TableAlignment.Left)
                    {
                        alignments[colIdx + s] = align;
                    }
                }

                int mark = arena.Begin();
                bool hasContent = false;
                int firstOffset = sourceOffset;
                List<InlineImageEntry> inlineImages = [];
                TextStyle cellStyle = isTh ? MarkdownStyles.TableHeader : MarkdownStyles.Plain;
                projector.AppendInlineNodes(cellElem.Children, fragmentBaseOffset, cellStyle, linkTarget: null, ref mark, ref hasContent, ref firstOffset, inlineImages);
                cells.Add(new TableCell
                {
                    Spans = arena.Commit(mark),
                    InlineImages = inlineImages.Count > 0 ? inlineImages : [],
                    ColSpan = colSpan,
                });
                colIdx += colSpan;
            }

            if (cells.Count > 0)
            {
                rows.Add(new TableRow { Cells = cells });
            }
        }

        if (rows.Count == 0)
        {
            return false;
        }

        destination.Add(new MarkdownBlock.Table
        {
            Rows = rows,
            Alignments = alignments,
            BlockquoteDepth = bqDepth,
            SourceOffset = sourceOffset,
            SourceLine = sourceLine,
        });
        return true;
    }

    private static void CollectTrElements(
        IReadOnlyList<HtmlNode> nodes,
        List<HtmlNode.Element> trElements,
        ref HtmlNode.Element? captionElement)
    {
        for (int i = 0; i < nodes.Count; i++)
        {
            if (nodes[i] is not HtmlNode.Element elem)
            {
                continue;
            }

            if (elem.TagKind == HtmlTagKind.Caption && captionElement is null)
            {
                captionElement = elem;
                continue;
            }

            if (elem.TagKind is HtmlTagKind.Thead or HtmlTagKind.Tbody or HtmlTagKind.Tfoot)
            {
                CollectTrElements(elem.Children, trElements, ref captionElement);
                continue;
            }

            if (elem.TagKind == HtmlTagKind.Tr)
            {
                trElements.Add(elem);
            }
        }
    }

    private MarkdownBlock.ImageStrip? TryBuildImageStripFromRow(
        HtmlNode.Element tr,
        int fragmentBaseOffset,
        int bqDepth,
        int? sourceLine)
    {
        List<ImageStripItem> items = [];
        int cellCount = 0;
        int firstOffset = fragmentBaseOffset + tr.SourceOffset;

        for (int c = 0; c < tr.Children.Count; c++)
        {
            HtmlNode child = tr.Children[c];
            if (child is HtmlNode.Comment || (child is HtmlNode.Text t && t.RawText.Span.IsWhiteSpace()))
            {
                continue;
            }

            if (child is not HtmlNode.Element cellElem || (cellElem.TagKind != HtmlTagKind.Td && cellElem.TagKind != HtmlTagKind.Th))
            {
                return null;
            }

            cellCount++;
            int? cellWidthPct = _attributes.TryGetPercentDimension(cellElem.Attributes, "width", out int wp) ? wp : null;
            int before = items.Count;
            if (!TryExtractOnlyImages(cellElem.Children, fragmentBaseOffset, inheritedLink: null, cellWidthPct, items))
            {
                return null;
            }

            if (items.Count == before)
            {
                return null;
            }
        }

        if (items.Count == 0 || cellCount == 0)
        {
            return null;
        }

        bool anyExplicitPercent = false;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].WidthPercent.HasValue)
            {
                anyExplicitPercent = true;
                break;
            }
        }

        if (!anyExplicitPercent && items.Count > 1)
        {
            int evenPct = Math.Max(1, 100 / items.Count);
            for (int i = 0; i < items.Count; i++)
            {
                ImageStripItem old = items[i];
                items[i] = new ImageStripItem
                {
                    Source = old.Source,
                    AltText = old.AltText,
                    LinkTarget = old.LinkTarget,
                    PreferredWidthPx = old.PreferredWidthPx,
                    PreferredHeightPx = old.PreferredHeightPx,
                    WidthPercent = evenPct,
                    DarkSource = old.DarkSource,
                    LightSource = old.LightSource,
                    ThemeVisibility = old.ThemeVisibility,
                    SourceOffset = old.SourceOffset,
                };
            }
        }

        return new MarkdownBlock.ImageStrip
        {
            Items = items,
            Centered = true,
            BlockquoteDepth = bqDepth,
            SourceOffset = firstOffset,
            SourceLine = sourceLine,
        };
    }

    private bool TryExtractOnlyImages(
        IReadOnlyList<HtmlNode> nodes,
        int fragmentBaseOffset,
        string? inheritedLink,
        int? inheritedWidthPct,
        List<ImageStripItem> destination)
    {
        for (int i = 0; i < nodes.Count; i++)
        {
            HtmlNode node = nodes[i];
            if (node is HtmlNode.Comment)
            {
                continue;
            }

            if (node is HtmlNode.Text textNode)
            {
                if (!textNode.RawText.Span.IsWhiteSpace())
                {
                    return false;
                }

                continue;
            }

            if (node is not HtmlNode.Element elem)
            {
                return false;
            }

            if (elem.TagKind == HtmlTagKind.Img)
            {
                if (!_media.TryBuildStripItem(elem, fragmentBaseOffset + elem.SourceOffset, inheritedLink, out ImageStripItem? item, inheritedWidthPct)
                    || item is null)
                {
                    return false;
                }

                destination.Add(item);
                continue;
            }

            if (elem.TagKind == HtmlTagKind.A)
            {
                string? href = _attributes.TryGet(elem.Attributes, "href", out string h) && !string.IsNullOrWhiteSpace(h)
                    ? h.Trim()
                    : inheritedLink;
                if (!TryExtractOnlyImages(elem.Children, fragmentBaseOffset, href, inheritedWidthPct, destination))
                {
                    return false;
                }

                continue;
            }

            if (elem.TagKind is HtmlTagKind.P or HtmlTagKind.Div or HtmlTagKind.Center)
            {
                if (!TryExtractOnlyImages(elem.Children, fragmentBaseOffset, inheritedLink, inheritedWidthPct, destination))
                {
                    return false;
                }

                continue;
            }

            return false;
        }

        return true;
    }
}
