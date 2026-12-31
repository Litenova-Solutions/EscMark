using EscMark.Html;
using EscMark.Markdown;
using EscMark.Markdown.Abstractions;
using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Layout.Regions;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Parsing.Extensions;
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

    [Fact]
    public void InlineHeadingImagesScreenshotGridsLinkedPicturesDetailsAndHtmlConstructsRender()
    {
        string md = """
            # <img src="docs/assets/fuse-icon.svg" width="32" height="32"> Fuse

            <table>
              <tr>
                <td width="50%"><img src="docs/shot-a.png" alt="Shot A"></td>
                <td width="50%"><img src="docs/shot-b.png" alt="Shot B"></td>
              </tr>
            </table>

            <a href="https://example.org/hero"><picture><source media="(prefers-color-scheme: dark)" srcset="hero-dark.png"><img src="hero-light.png" alt="Hero"></picture></a>

            - List item intro
              ![Item Screenshot](docs/item.png)

            <details open>
              <summary>Code Example</summary>

            ```csharp
            var answer = 42;
            ```

            </details>

            <pre><code class="language-json">{"ok": true}</code></pre>

            <p align="right">Right aligned text<br/>Second line</p>

            <dl>
              <dt>Term</dt>
              <dd>Definition</dd>
            </dl>

            <figure>
              <img src="docs/fig.png" alt="Figure">
              <figcaption>Figure caption</figcaption>
            </figure>
            """;

        IMarkdownDocument doc = _factory.Create(md);
        DocumentLayout layout = doc.CreateLayout(new DocumentLayoutOptions { MaxColumns = 100, UseScaledHeadings = true });

        // Inline <img> inside H1 heading.
        Assert.Contains(layout.InlineImages, static img =>
            img.Source == "docs/assets/fuse-icon.svg"
            && img.PreferredWidthPx == 32
            && img.PreferredHeightPx == 32);

        // HTML table 50%/50% image grid becomes an ImageStrip with WidthPercent == 50.
        ImageStripRegion grid = Assert.Single(layout.ImageStrips);
        Assert.Equal(2, grid.Items.Count);
        Assert.Equal(50, grid.Items[0].WidthPercent);
        Assert.Equal(50, grid.Items[1].WidthPercent);

        // <a href><picture>...</picture></a> becomes a linked Image block with dark source.
        Assert.Contains(layout.Images, static img =>
            img.LinkTarget == "https://example.org/hero"
            && img.DarkSource == "hero-dark.png"
            && img.Source == "hero-light.png");

        // Image inside list item continuation line.
        Assert.Contains(layout.Images, static img => img.Source == "docs/item.png");

        // <details open> with nested Markdown code fence.
        DetailsRegion details = Assert.Single(layout.DetailsSections);
        Assert.True(details.IsInitiallyOpen);
        Assert.True(details.BodyEndLineIndexExclusive > details.BodyStartLineIndex);
        Assert.Contains(doc.Blocks.OfType<MarkdownBlock.CodeFence>(), static c => c.LanguageLabel == "csharp" && c.RawCode.Contains("answer = 42", StringComparison.Ordinal));

        // <pre><code class="language-json">
        Assert.Contains(doc.Blocks.OfType<MarkdownBlock.CodeFence>(), static c => c.LanguageLabel == "json" && c.RawCode.Contains("\"ok\": true", StringComparison.Ordinal));

        // align="right" preserved on paragraph block.
        Assert.Contains(doc.Blocks.OfType<MarkdownBlock.StyledText>(), static p => p.Alignment == TextAlignment.Right);

        // <br/>, <dl>/<dt>/<dd>, and <figcaption> text rendered.
        string allPlain = string.Join('\n', layout.Lines.Select(static l => l.ExtractPlainText()));
        Assert.Contains("Right aligned text", allPlain, StringComparison.Ordinal);
        Assert.Contains("Second line", allPlain, StringComparison.Ordinal);
        Assert.Contains("Term", allPlain, StringComparison.Ordinal);
        Assert.Contains("Definition", allPlain, StringComparison.Ordinal);
        Assert.Contains("Figure caption", allPlain, StringComparison.Ordinal);
    }

    [Fact]
    public void AllFiveGitHubAlerts_ParseAsDistinctCalloutsWithoutSharedBlockquoteSeparator()
    {
        const string md = """
            > [!NOTE]
            > Note body.

            > [!TIP]
            > Tip body.

            > [!IMPORTANT]
            > Important body.

            > [!WARNING]
            > Warning body.

            > [!CAUTION]
            > Caution body.
            """;

        IMarkdownDocument doc = _factory.Create(md);
        DocumentLayout layout = doc.CreateLayout(new DocumentLayoutOptions { MaxColumns = 80, UseScaledHeadings = true });

        Assert.Equal(5, layout.Callouts.Count);
        Assert.Equal(AlertKind.Note, layout.Callouts[0].Kind);
        Assert.Equal(AlertKind.Tip, layout.Callouts[1].Kind);
        Assert.Equal(AlertKind.Important, layout.Callouts[2].Kind);
        Assert.Equal(AlertKind.Warning, layout.Callouts[3].Kind);
        Assert.Equal(AlertKind.Caution, layout.Callouts[4].Kind);

        // Separator blank lines between consecutive alerts must not inherit blockquote depth.
        for (int i = 0; i < layout.Callouts.Count - 1; i++)
        {
            int gapLine = layout.Callouts[i].EndVisualLineExclusive;
            Assert.True(gapLine < layout.Callouts[i + 1].StartVisualLine);
            Assert.Equal(string.Empty, layout.Lines[gapLine].ExtractPlainText().Trim());
        }
    }

    [Fact]
    public void MixedDetailsBlocks_ReceiveDistinctIdsAcrossMarkdownAndHtmlPaths()
    {
        const string md = """
            <details open>
            <summary>With code</summary>

            ```csharp
            int x = 1;
            ```

            </details>

            <details>
            <summary>Plain HTML</summary>
            <p>Closed by default.</p>
            </details>
            """;

        IMarkdownDocument doc = _factory.Create(md);
        DocumentLayout layout = doc.CreateLayout(new DocumentLayoutOptions { MaxColumns = 80, UseScaledHeadings = true });

        Assert.Equal(2, layout.DetailsSections.Count);
        Assert.NotEqual(layout.DetailsSections[0].Id, layout.DetailsSections[1].Id);
        Assert.True(layout.DetailsSections[0].IsInitiallyOpen);
        Assert.False(layout.DetailsSections[1].IsInitiallyOpen);
    }

    [Fact]
    public void MultiLineLinkedPicture_ProjectsAsLinkedImageWithoutLeakedAnchorTags()
    {
        const string md = """
            <a href="https://example.org/project">
              <picture>
                <source media="(prefers-color-scheme: dark)" srcset="assets/dark.svg">
                <img src="assets/light.svg" alt="Logo" width="64">
              </picture>
            </a>
            """;

        IMarkdownDocument doc = _factory.Create(md);
        DocumentLayout layout = doc.CreateLayout(new DocumentLayoutOptions { MaxColumns = 80, UseScaledHeadings = true });

        ImageRegion img = Assert.Single(layout.Images);
        Assert.Equal("https://example.org/project", img.LinkTarget);
        Assert.Equal("assets/dark.svg", img.DarkSource);
        Assert.Equal("assets/light.svg", img.Source);

        string allPlain = string.Join('\n', layout.Lines.Select(static l => l.ExtractPlainText()));
        Assert.DoesNotContain("<a href", allPlain, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("</a>", allPlain, StringComparison.OrdinalIgnoreCase);
    }
}
