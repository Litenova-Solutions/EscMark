using EscMark.Html.Abstractions.Nodes;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Parsing.Html;

/// <summary>
/// Projects parsed HTML <c>&lt;picture&gt;</c> and <c>&lt;img&gt;</c> elements into native <see cref="MarkdownBlock.Image"/> blocks or inline badge pills.
/// </summary>
internal sealed class HtmlMediaProjector
{
    private readonly HtmlAttributeLookup _attributes;
    private readonly HtmlInlineStyleMapper _styles;

    public HtmlMediaProjector(HtmlAttributeLookup attributes, HtmlInlineStyleMapper styles)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        ArgumentNullException.ThrowIfNull(styles);
        _attributes = attributes;
        _styles = styles;
    }

    public MarkdownBlock.Image? ProjectPicture(
        HtmlNode.Element picture,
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

        for (int i = 0; i < picture.Children.Count; i++)
        {
            if (picture.Children[i] is not HtmlNode.Element child)
            {
                continue;
            }

            if (child.TagKind == HtmlTagKind.Source)
            {
                if (_attributes.TryGet(child.Attributes, "srcset", out string srcset)
                    && !string.IsNullOrWhiteSpace(srcset))
                {
                    string candidate = _attributes.ExtractFirstSrcsetUrl(srcset);
                    if (_attributes.TryGet(child.Attributes, "media", out string media))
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
            else if (child.TagKind == HtmlTagKind.Img)
            {
                if (_attributes.TryGet(child.Attributes, "src", out string src) && !string.IsNullOrWhiteSpace(src))
                {
                    fallbackSource = src.Trim();
                }

                if (_attributes.TryGet(child.Attributes, "alt", out string alt))
                {
                    altText = alt.Trim();
                }

                if (_attributes.TryGetPixelDimension(child.Attributes, "width", out int w))
                {
                    prefW = w;
                }

                if (_attributes.TryGetPixelDimension(child.Attributes, "height", out int h))
                {
                    prefH = h;
                }
            }
        }

        string? resolved = fallbackSource ?? darkSource ?? lightSource;
        if (string.IsNullOrWhiteSpace(resolved))
        {
            return null;
        }

        return new MarkdownBlock.Image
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
        };
    }

    public MarkdownBlock.Image? TryCreateStandaloneImage(
        HtmlNode.Element image,
        int sourceOffset,
        int bqDepth,
        int? sourceLine,
        bool centered,
        string? linkTarget,
        bool hasInlineContent)
    {
        if (!_attributes.TryGet(image.Attributes, "src", out string src) || string.IsNullOrWhiteSpace(src))
        {
            return null;
        }

        string trimmedSrc = src.Trim();
        if (hasInlineContent)
        {
            return null;
        }

        _attributes.TryGet(image.Attributes, "alt", out string alt);
        int? prefW = _attributes.TryGetPixelDimension(image.Attributes, "width", out int w) ? w : null;
        int? prefH = _attributes.TryGetPixelDimension(image.Attributes, "height", out int h) ? h : null;
        bool imgCentered = centered || _attributes.IsAlignCenter(image.Attributes);

        return new MarkdownBlock.Image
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
        };
    }

    public MarkdownBlock.ImageStrip? TryCreateImageStrip(
        IReadOnlyList<HtmlNode> nodes,
        int fragmentBaseOffset,
        int bqDepth,
        int? sourceLine,
        bool centered,
        string? inheritedLinkTarget,
        MarkdownInlineParser inlines)
    {
        if (nodes.Count == 0)
        {
            return null;
        }

        List<ImageStripItem>? items = null;
        bool hasLinkedWrapper = false;
        int firstOffset = fragmentBaseOffset;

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
                    return null;
                }

                continue;
            }

            if (node is not HtmlNode.Element elem)
            {
                return null;
            }

            if (elem.TagKind == HtmlTagKind.Img)
            {
                if (!TryBuildStripItem(elem, fragmentBaseOffset + elem.SourceOffset, inheritedLinkTarget, out ImageStripItem? item) || item is null)
                {
                    return null;
                }

                items ??= [];
                if (items.Count == 0)
                {
                    firstOffset = item.SourceOffset;
                }

                items.Add(item);
                continue;
            }

            if (elem.TagKind == HtmlTagKind.A)
            {
                string? href = _attributes.TryGet(elem.Attributes, "href", out string h) && !string.IsNullOrWhiteSpace(h)
                    ? h.Trim()
                    : inheritedLinkTarget;
                int beforeCount = items?.Count ?? 0;

                for (int c = 0; c < elem.Children.Count; c++)
                {
                    HtmlNode child = elem.Children[c];
                    if (child is HtmlNode.Comment)
                    {
                        continue;
                    }

                    if (child is HtmlNode.Text childText)
                    {
                        if (!childText.RawText.Span.IsWhiteSpace())
                        {
                            return null;
                        }

                        continue;
                    }

                    if (child is not HtmlNode.Element childElem || childElem.TagKind != HtmlTagKind.Img)
                    {
                        return null;
                    }

                    if (!TryBuildStripItem(childElem, fragmentBaseOffset + childElem.SourceOffset, href, out ImageStripItem? item) || item is null)
                    {
                        return null;
                    }

                    items ??= [];
                    if (items.Count == 0)
                    {
                        firstOffset = fragmentBaseOffset + elem.SourceOffset;
                    }

                    items.Add(item);
                }

                if ((items?.Count ?? 0) == beforeCount)
                {
                    return null;
                }

                hasLinkedWrapper = true;
                continue;
            }

            return null;
        }

        if (items is null || items.Count == 0 || (items.Count == 1 && !hasLinkedWrapper))
        {
            return null;
        }

        for (int i = 0; i < items.Count; i++)
        {
            ImageStripItem item = items[i];
            string label = !string.IsNullOrWhiteSpace(item.AltText)
                ? item.AltText
                : !string.IsNullOrWhiteSpace(item.LinkTarget)
                    ? UrlHumanizer.Humanize(item.LinkTarget)
                    : UrlHumanizer.Humanize(item.Source);
            string? target = !string.IsNullOrWhiteSpace(item.LinkTarget) ? item.LinkTarget : item.Source;
            if (!string.IsNullOrWhiteSpace(target))
            {
                inlines.RegisterLink(label, target);
            }
        }

        return new MarkdownBlock.ImageStrip
        {
            Items = items,
            Centered = centered,
            BlockquoteDepth = bqDepth,
            SourceOffset = firstOffset,
            SourceLine = sourceLine,
        };
    }

    private bool TryBuildStripItem(HtmlNode.Element image, int sourceOffset, string? linkTarget, out ImageStripItem? item)
    {
        item = null;
        if (!_attributes.TryGet(image.Attributes, "src", out string src) || string.IsNullOrWhiteSpace(src))
        {
            return false;
        }

        _attributes.TryGet(image.Attributes, "alt", out string alt);
        int? prefW = _attributes.TryGetPixelDimension(image.Attributes, "width", out int w) ? w : null;
        int? prefH = _attributes.TryGetPixelDimension(image.Attributes, "height", out int h) ? h : null;
        item = new ImageStripItem
        {
            Source = src.Trim(),
            AltText = alt.Trim(),
            LinkTarget = linkTarget,
            PreferredWidthPx = prefW,
            PreferredHeightPx = prefH,
            SourceOffset = sourceOffset,
        };
        return true;
    }

    public void AppendInlineImageBadge(
        HtmlNode.Element image,
        int sourceOffset,
        string? linkTarget,
        MarkdownInlineParser inlines,
        SpanSlabArena arena,
        ref int mark,
        ref bool hasInlineContent,
        ref int inlineFirstOffset)
    {
        _attributes.TryGet(image.Attributes, "alt", out string alt);
        _attributes.TryGet(image.Attributes, "src", out string src);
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
            arena.Add(new StyledSpan("  ", MarkdownStyles.NonSelectablePadding), ref mark);
        }

        string? target = !string.IsNullOrWhiteSpace(linkTarget)
            ? linkTarget
            : !string.IsNullOrWhiteSpace(src) ? src.Trim() : null;
        if (target is not null)
        {
            inlines.RegisterLink(label, target);
        }

        arena.Add(new StyledSpan($" {label} ", _styles.BadgePillStyle, target, new SourceRange(sourceOffset, 1)), ref mark);
    }
}
