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
}
