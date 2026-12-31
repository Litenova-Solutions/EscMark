using EscMark.Html;
using EscMark.Html.Abstractions;
using EscMark.Html.Abstractions.Nodes;
using EscMark.Html.Abstractions.Scanning;
using Xunit;

namespace EscMark.Tests.Scenarios;

[Trait("Category", "Functional")]
public sealed class HtmlParserTests
{
    private readonly IHtmlParser _parser = HtmlParserFactory.CreateDefault();

    [Fact]
    public void ParseFragmentBuildsStructuredTreeStripsScriptsAndPreservesSourceOffsets()
    {
        string html = """
            <!-- comment -->
            <div align="center">
              <script>alert("ignored");</script>
              <picture>
                <source media="(prefers-color-scheme: dark)" srcset="dark.png">
                <img src="light.png" alt="Logo &amp; Brand" height="72">
              </picture>
              <p>Hello <strong>world</strong> &mdash; 1 &lt; 2</p>
            </div>
            """;

        HtmlFragment fragment = _parser.ParseFragment(html);
        HtmlNode.Element div = Assert.Single(fragment.Nodes.OfType<HtmlNode.Element>());
        Assert.Equal(HtmlTagKind.Div, div.TagKind);
        Assert.Contains(div.Attributes, static a => a.Name == "align" && a.Value == "center");
        Assert.DoesNotContain(div.Children.OfType<HtmlNode.Element>(), static e => e.TagKind == HtmlTagKind.Script);

        HtmlNode.Element picture = Assert.Single(div.Children.OfType<HtmlNode.Element>(), static e => e.TagKind == HtmlTagKind.Picture);
        HtmlNode.Element img = Assert.Single(picture.Children.OfType<HtmlNode.Element>(), static e => e.TagKind == HtmlTagKind.Img);
        Assert.True(img.IsSelfClosing);
        Assert.Contains(img.Attributes, static a => a.Name == "alt" && a.Value == "Logo & Brand");

        HtmlNode.Element paragraph = Assert.Single(div.Children.OfType<HtmlNode.Element>(), static e => e.TagKind == HtmlTagKind.P);
        Assert.Contains(paragraph.Children.OfType<HtmlNode.Element>(), static e => e.TagKind == HtmlTagKind.Strong);
        Assert.True(paragraph.SourceLineOffset >= 6);
    }

    [Fact]
    public void PreserveCommentsOptionRetainsHtmlComments()
    {
        HtmlFragment fragment = _parser.ParseFragment("<!-- hello --><span>ok</span>", new HtmlParseOptions { PreserveComments = true });

        HtmlNode.Comment comment = Assert.Single(fragment.Nodes.OfType<HtmlNode.Comment>());
        Assert.Equal(" hello ", comment.Content.ToString());
        Assert.Single(fragment.Nodes.OfType<HtmlNode.Element>(), static e => e.TagKind == HtmlTagKind.Span);
    }

    [Fact]
    public void EntityDecoderHandlesNamedDecimalHexAndInvalidReferences()
    {
        Assert.Equal("A & B — ✓ €", _parser.Entities.Decode("A &amp; B &mdash; &#x2713; &#8364;"));
        Assert.Equal("plain text", _parser.Entities.Decode("plain text"));
        Assert.False(_parser.Entities.TryDecode("&unknown;".AsSpan(), out _, out _));
        Assert.True(_parser.Entities.TryDecode("&#x0041;".AsSpan(), out int consumed, out string decoded));
        Assert.Equal(8, consumed);
        Assert.Equal("A", decoded);
    }

    [Fact]
    public void BlockAndInlineScannersDetectBoundariesContainerDepthAndInlineFormatting()
    {
        Assert.True(_parser.BlockScanner.TryDetectBlockStart("<div align=\"center\">".AsSpan(), out HtmlBlockBoundary divBoundary));
        Assert.Equal(HtmlBlockEndKind.BlankLine, divBoundary.EndKind);
        Assert.Equal("div", divBoundary.MultiLineContainerTag);

        int depth = _parser.BlockScanner.UpdateContainerDepth("<div><div>".AsSpan(), "div".AsSpan(), 0);
        Assert.Equal(2, depth);
        depth = _parser.BlockScanner.UpdateContainerDepth("</div></div>".AsSpan(), "div".AsSpan(), depth);
        Assert.Equal(0, depth);

        string inline = "Press <kbd>Ctrl+P</kbd> or <a href=\"https://example.org\">open</a><br/>now";
        int kbdPos = inline.IndexOf("<kbd>", StringComparison.Ordinal);
        Assert.True(_parser.InlineScanner.TryScanInline(inline.AsSpan(), kbdPos, out HtmlInlineMatch kbdMatch));
        Assert.Equal(HtmlInlineMatchKind.PairedTag, kbdMatch.Kind);
        Assert.Equal(HtmlTagKind.Kbd, kbdMatch.TagKind);
        Assert.Equal("Ctrl+P", inline.Substring(kbdMatch.InnerStart, kbdMatch.InnerLength));

        int linkPos = inline.IndexOf("<a ", StringComparison.Ordinal);
        Assert.True(_parser.InlineScanner.TryScanInline(inline.AsSpan(), linkPos, out HtmlInlineMatch linkMatch));
        Assert.Equal(HtmlInlineMatchKind.PairedTag, linkMatch.Kind);
        Assert.Equal(HtmlTagKind.A, linkMatch.TagKind);
        Assert.Equal("https://example.org", linkMatch.Href);

        int brPos = inline.IndexOf("<br/>", StringComparison.Ordinal);
        Assert.True(_parser.InlineScanner.TryScanInline(inline.AsSpan(), brPos, out HtmlInlineMatch brMatch));
        Assert.Equal(HtmlInlineMatchKind.VoidTag, brMatch.Kind);
        Assert.Equal(HtmlTagKind.Br, brMatch.TagKind);
    }

    [Fact]
    public void InlineScannerParsesImgAttributesAndSpanTags()
    {
        string html = "Logo <img src=\"docs/assets/fuse-icon.svg\" alt=\"Fuse logo\" width=\"32\" height=\"32\"> and <img src=\"chart.png\" width=\"50%\"> in <span>styled</span>.";

        int firstImgPos = html.IndexOf("<img ", StringComparison.Ordinal);
        Assert.True(_parser.InlineScanner.TryScanInline(html.AsSpan(), firstImgPos, out HtmlInlineMatch firstImg));
        Assert.Equal(HtmlInlineMatchKind.InlineImage, firstImg.Kind);
        Assert.Equal(HtmlTagKind.Img, firstImg.TagKind);
        Assert.NotNull(firstImg.Image);
        Assert.Equal("docs/assets/fuse-icon.svg", firstImg.Image.Source);
        Assert.Equal("Fuse logo", firstImg.Image.AltText);
        Assert.Equal(32, firstImg.Image.WidthPx);
        Assert.Equal(32, firstImg.Image.HeightPx);
        Assert.Null(firstImg.Image.WidthPercent);

        int pctImgPos = html.IndexOf("<img src=\"chart.png\"", StringComparison.Ordinal);
        Assert.True(_parser.InlineScanner.TryScanInline(html.AsSpan(), pctImgPos, out HtmlInlineMatch pctImg));
        Assert.Equal(HtmlInlineMatchKind.InlineImage, pctImg.Kind);
        Assert.NotNull(pctImg.Image);
        Assert.Equal("chart.png", pctImg.Image.Source);
        Assert.Equal(50, pctImg.Image.WidthPercent);
        Assert.Null(pctImg.Image.WidthPx);

        int spanPos = html.IndexOf("<span>", StringComparison.Ordinal);
        Assert.True(_parser.InlineScanner.TryScanInline(html.AsSpan(), spanPos, out HtmlInlineMatch spanMatch));
        Assert.Equal(HtmlInlineMatchKind.PairedTag, spanMatch.Kind);
        Assert.Equal(HtmlTagKind.Span, spanMatch.TagKind);
        Assert.Equal("styled", html.Substring(spanMatch.InnerStart, spanMatch.InnerLength));

        string linked = "<a href=\"https://example.org\"><img src=\"badge.png\" alt=\"a > b\"></a>";
        Assert.True(_parser.InlineScanner.TryScanInline(linked.AsSpan(), 0, out HtmlInlineMatch linkedMatch));
        Assert.Equal(HtmlInlineMatchKind.PairedTag, linkedMatch.Kind);
        Assert.Equal(HtmlTagKind.A, linkedMatch.TagKind);
        Assert.Equal("https://example.org", linkedMatch.Href);
        string innerLinked = linked.Substring(linkedMatch.InnerStart, linkedMatch.InnerLength);
        Assert.True(_parser.InlineScanner.TryScanInline(innerLinked.AsSpan(), 0, out HtmlInlineMatch innerImg));
        Assert.Equal(HtmlInlineMatchKind.InlineImage, innerImg.Kind);
        Assert.NotNull(innerImg.Image);
        Assert.Equal("badge.png", innerImg.Image.Source);
        Assert.Equal("a > b", innerImg.Image.AltText);
    }

    [Fact]
    public void BlockScannerAndParserHandleDetailsLinkedPictureDlAndCaption()
    {
        string details = "<details open><summary>Title</summary>\n\nBody\n</details>";
        Assert.True(_parser.BlockScanner.TryDetectBlockStart("<details open>".AsSpan(), out HtmlBlockBoundary detailsBoundary));
        Assert.Equal("details", detailsBoundary.MultiLineContainerTag);

        HtmlFragment detailsFragment = _parser.ParseFragment(details);
        HtmlNode.Element detailsEl = Assert.Single(detailsFragment.Nodes.OfType<HtmlNode.Element>());
        Assert.Equal(HtmlTagKind.Details, detailsEl.TagKind);
        Assert.Contains(detailsEl.Attributes, static a => a.Name == "open");
        Assert.Contains(detailsEl.Children.OfType<HtmlNode.Element>(), static e => e.TagKind == HtmlTagKind.Summary);
        Assert.Contains(detailsEl.Children.OfType<HtmlNode.Text>(), static t => t.RawText.Span.Contains("Body".AsSpan(), StringComparison.Ordinal));

        string linkedPic = "<a href=\"https://example.com\"><picture><source srcset=\"dark.png\"><img src=\"light.png\"></picture></a>";
        Assert.True(_parser.BlockScanner.TryDetectBlockStart(linkedPic.AsSpan(), out HtmlBlockBoundary linkedPicBoundary));
        Assert.Equal(HtmlBlockEndKind.BlankLine, linkedPicBoundary.EndKind);
        Assert.Null(linkedPicBoundary.MultiLineContainerTag);
        Assert.True(_parser.BlockScanner.TryDetectBlockStart("<a href=\"https://example.com\"><picture>".AsSpan(), out HtmlBlockBoundary openPicBoundary));
        Assert.Equal("a", openPicBoundary.MultiLineContainerTag);
        Assert.False(_parser.BlockScanner.TryDetectBlockStart("<a href=\"https://example.com\">word</a> followed by prose".AsSpan(), out _));

        HtmlFragment linkedPicFragment = _parser.ParseFragment(linkedPic);
        HtmlNode.Element anchor = Assert.Single(linkedPicFragment.Nodes.OfType<HtmlNode.Element>());
        Assert.Equal(HtmlTagKind.A, anchor.TagKind);
        HtmlNode.Element picture = Assert.Single(anchor.Children.OfType<HtmlNode.Element>());
        Assert.Equal(HtmlTagKind.Picture, picture.TagKind);
        Assert.Contains(picture.Children.OfType<HtmlNode.Element>(), static e => e.TagKind == HtmlTagKind.Source);
        Assert.Contains(picture.Children.OfType<HtmlNode.Element>(), static e => e.TagKind == HtmlTagKind.Img);

        HtmlFragment dlFragment = _parser.ParseFragment("<dl><dt>Term</dt><dd>Def</dd></dl>");
        HtmlNode.Element dl = Assert.Single(dlFragment.Nodes.OfType<HtmlNode.Element>());
        Assert.Equal(HtmlTagKind.Dl, dl.TagKind);
        Assert.Contains(dl.Children.OfType<HtmlNode.Element>(), static e => e.TagKind == HtmlTagKind.Dt);
        Assert.Contains(dl.Children.OfType<HtmlNode.Element>(), static e => e.TagKind == HtmlTagKind.Dd);

        HtmlFragment tableFragment = _parser.ParseFragment("<table><caption>Cap</caption><tr><td>Cell</td></tr></table>");
        HtmlNode.Element table = Assert.Single(tableFragment.Nodes.OfType<HtmlNode.Element>());
        Assert.Equal(HtmlTagKind.Table, table.TagKind);
        Assert.Contains(table.Children.OfType<HtmlNode.Element>(), static e => e.TagKind == HtmlTagKind.Caption);
    }
}
