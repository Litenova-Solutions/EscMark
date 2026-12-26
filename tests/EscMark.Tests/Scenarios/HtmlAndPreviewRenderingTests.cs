using EscMark.Html;
using EscMark.Markdown;
using EscMark.Markdown.Abstractions;
using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Tests.Fixtures;
using EscMark.Workbench.Abstractions.Views.Layout;
using Xunit;

namespace EscMark.Tests.Scenarios;

[Trait("Category", "Functional")]
public sealed class HtmlAndPreviewRenderingTests
{
    private readonly IMarkdownDocumentFactory _factory = MarkdownDocumentFactory.CreateDefault(HtmlParserFactory.CreateDefault());

    [Fact]
    public void ReadmeHtmlHeaderRendersCenteredDarkLightLogoBadgesAndDetailsNatively()
    {
        string readmeText = File.ReadAllText(RepoPaths.ReadmePath);
        IMarkdownDocument doc = _factory.Create(readmeText);
        DocumentLayout layout = doc.CreateLayout(new DocumentLayoutOptions { MaxColumns = 100, UseScaledHeadings = true });

        // The <picture> lockup in README.md must parse into a centered ImageRegion with distinct dark & light sources and preferred height 72.
        ImageRegion logo = Assert.Single(layout.Images, static img =>
            img.DarkSource is not null
            && img.LightSource is not null
            && img.DarkSource.Contains("escmark-lockup-dark.png", StringComparison.Ordinal)
            && img.LightSource.Contains("escmark-lockup-light.png", StringComparison.Ordinal));
        Assert.True(logo.Centered);
        Assert.Equal(72, logo.PreferredHeightPx);

        // No raw HTML wrapper tags or HTML comments should leak outside inline code spans.
        string nonCodePlain = string.Join(
            '\n',
            layout.Lines.Select(static l => string.Concat(
                l.Spans.ToArray()
                    .Where(static s => s.Style.Background != ColorSlot.Surface)
                    .Select(static s => s.Text))));
        Assert.DoesNotContain("<div", nonCodePlain, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<picture", nonCodePlain, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<source", nonCodePlain, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<details", nonCodePlain, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<summary", nonCodePlain, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<!--", nonCodePlain, StringComparison.Ordinal);

        string allPlain = string.Join('\n', layout.Lines.Select(static l => l.ExtractPlainText()));

        // Centered tagline, badge strip, and <details>/<summary> title must render cleanly with all links preserved.
        Assert.Contains("Fast, native Markdown viewer and editor built with C# Native AOT.", allPlain, StringComparison.Ordinal);
        Assert.Contains("Manual APT setup (Deb822)", allPlain, StringComparison.Ordinal);
        Assert.Contains(doc.Links, static l => l.Url.Contains("github.com/Litenova-Solutions/EscMark", StringComparison.Ordinal));
        ImageStripRegion badgeStrip = Assert.Single(layout.ImageStrips);
        Assert.True(badgeStrip.Centered);
        Assert.Equal(5, badgeStrip.Items.Count);
        Assert.Equal("Latest Release", badgeStrip.Items[0].AltText);
        Assert.Contains("img.shields.io", badgeStrip.Items[0].Source, StringComparison.Ordinal);

        // Verify HTML paragraphs retain their exact source line numbers for the preview gutter.
        StyledLine taglineLine = Assert.Single(layout.Lines, static l => l.ExtractPlainText().Contains("Fast, native Markdown viewer", StringComparison.Ordinal));
        Assert.Equal(8, taglineLine.SourceLineNumber);

        // Verify workbench resolves dark vs light image bounds cleanly for both themes.
        using var darkSession = new WorkbenchTestSession(RepoPaths.ReadmePath, ViewMode.Preview, showFileTree: false, widthPx: 1440, heightPx: 900, theme: "rider-dark");
        using var lightSession = new WorkbenchTestSession(RepoPaths.ReadmePath, ViewMode.Preview, showFileTree: false, widthPx: 1440, heightPx: 900, theme: "rider-light");

        ImageRegion darkLogo = darkSession.Workbench.Document.Layout.Images[0];
        ImageRegion lightLogo = lightSession.Workbench.Document.Layout.Images[0];
        Assert.NotNull(darkSession.Workbench.Preview.ComputeImageBounds(darkLogo));
        Assert.NotNull(lightSession.Workbench.Preview.ComputeImageBounds(lightLogo));
    }

    [Fact]
    public void NativeHtmlBlocksAndInlineTagsRenderWithoutLeakingRawMarkup()
    {
        string md = """
            <!-- Hidden HTML comment block -->

            <div align="center">
              <h2>Centered HTML Title</h2>
              <p><strong>Bold</strong>, <em>Italic</em>, <code>code()</code>, <kbd>Ctrl+P</kbd>, <del>Removed</del>, <u>Under</u>, and <a href="https://example.org/docs">Docs</a>.</p>
            </div>

            <details>
              <summary>Expandable Notes</summary>
              <p>Inside details with a line<br/>break.</p>
            </details>

            <table>
              <thead>
                <tr><th align="left">Tool</th><th align="right">Latency</th></tr>
              </thead>
              <tbody>
                <tr><td>EscMark</td><td align="right">20 ms</td></tr>
              </tbody>
            </table>

            <ul>
              <li>First HTML item</li>
              <li>Second HTML item</li>
            </ul>

            <blockquote><p>Quoted HTML paragraph.</p></blockquote>

            <hr/>

            Paragraph with <!-- hidden inline comment --> <kbd>Esc</kbd> and <strong>inline bold</strong>.
            """;

        IMarkdownDocument doc = _factory.Create(md);
        DocumentLayout layout = doc.CreateLayout(new DocumentLayoutOptions { MaxColumns = 90, UseScaledHeadings = true });

        string allPlain = string.Join('\n', layout.Lines.Select(static l => l.ExtractPlainText()));
        Assert.DoesNotContain("Hidden HTML comment", allPlain, StringComparison.Ordinal);
        Assert.DoesNotContain("hidden inline comment", allPlain, StringComparison.Ordinal);
        Assert.DoesNotContain("<div", allPlain, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<table", allPlain, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<kbd", allPlain, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<strong", allPlain, StringComparison.OrdinalIgnoreCase);

        Assert.Contains("Centered HTML Title", allPlain, StringComparison.Ordinal);
        Assert.Contains("Expandable Notes", allPlain, StringComparison.Ordinal);
        Assert.Contains("Inside details with a line", allPlain, StringComparison.Ordinal);
        Assert.Contains("break.", allPlain, StringComparison.Ordinal);
        Assert.Contains("EscMark", allPlain, StringComparison.Ordinal);
        Assert.Contains("20 ms", allPlain, StringComparison.Ordinal);
        Assert.Contains("First HTML item", allPlain, StringComparison.Ordinal);
        Assert.Contains("Second HTML item", allPlain, StringComparison.Ordinal);
        Assert.Contains("Quoted HTML paragraph.", allPlain, StringComparison.Ordinal);
        Assert.Contains("Ctrl+P", allPlain, StringComparison.Ordinal);
        Assert.Contains("inline bold", allPlain, StringComparison.Ordinal);

        Assert.Contains(doc.Blocks.OfType<MarkdownBlock.Heading>(), static h => h.Level == 2 && h.Centered);
        Assert.Single(doc.Blocks.OfType<MarkdownBlock.Table>());
        Assert.Single(doc.Blocks.OfType<MarkdownBlock.HorizontalRule>());
        Assert.Contains(doc.Links, static l => l.Url == "https://example.org/docs");

        // Verify inline HTML style flags are applied accurately.
        StyledSpan[] allSpans = layout.Lines.SelectMany(static l => l.Spans.ToArray()).ToArray();
        Assert.Contains(allSpans, static s => s.Text.Contains("inline bold", StringComparison.Ordinal) && s.Style.Flags.HasFlag(TextStyleFlags.Bold));
        Assert.Contains(allSpans, static s => s.Text.Contains("Removed", StringComparison.Ordinal) && s.Style.Flags.HasFlag(TextStyleFlags.Strikethrough));
        Assert.Contains(allSpans, static s => s.Text.Contains("Esc", StringComparison.Ordinal) && s.Style.Background == ColorSlot.Surface);
    }
}
