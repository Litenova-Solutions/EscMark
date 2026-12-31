using EscMark.Html;
using EscMark.Markdown;
using EscMark.Markdown.Abstractions;
using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Layout.Regions;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Parsing.Extensions;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Abstractions.Tables;
using Xunit;

namespace EscMark.Tests.Scenarios;

[Trait("Category", "Functional")]
public sealed class MarkdownParsingTests
{
    private readonly IMarkdownDocumentFactory _factory = MarkdownDocumentFactory.CreateDefault(HtmlParserFactory.CreateDefault());

    [Fact]
    public void EmptySingleLineAndCrlfDocumentsAreConsistent()
    {
        IMarkdownDocument empty = _factory.Create(string.Empty);
        Assert.Empty(empty.Blocks);
        Assert.Empty(empty.CreateLayout(new DocumentLayoutOptions { MaxColumns = 80 }).Lines);
        Assert.Equal(empty.SourceLines.Count, empty.Highlight().Lines.Count);

        IMarkdownDocument single = _factory.Create("hello world");
        Assert.Single(single.Blocks);
        Assert.Single(single.Highlight().Lines);

        string lf = "# Title\n\nParagraph with **bold**, *italic*, ~~strike~~, and `code`.\n\n- [ ] todo\n- [x] done\n";
        string crlf = lf.Replace("\n", "\r\n", StringComparison.Ordinal);
        DocumentLayout lfLayout = _factory.Create(lf).CreateLayout(new DocumentLayoutOptions { MaxColumns = 80 });
        DocumentLayout crlfLayout = _factory.Create(crlf).CreateLayout(new DocumentLayoutOptions { MaxColumns = 80 });

        Assert.Equal(lfLayout.Lines.Count, crlfLayout.Lines.Count);
        for (int i = 0; i < lfLayout.Lines.Count; i++)
        {
            Assert.Equal(lfLayout.Lines[i].ExtractPlainText(), crlfLayout.Lines[i].ExtractPlainText());
        }
    }

    [Fact]
    public void CommonMarkAndGfmConstructsParseAccurately()
    {
        string md = """
            Setext H1
            =========

            Setext H2
            ---------

            ### ATX H3 ###

            * * *

            Entities: &amp; &lt; &gt; &quot; &middot; &#123; &#x7D;

            foo_bar_baz \*escaped\* ***bolditalic*** ``code ` with backtick``

            [Ref Link][myref] and [myref][] and <https://angle.example.com> and https://bare.example.com/path

            [![Alt Img](docs/a.png)](https://linked.example.com)

            [myref]: https://ref.example.com "Title"

            - [x] Checked item
            - [ ] Unchecked item
            """;

        IMarkdownDocument doc = _factory.Create(md);
        Assert.Single(doc.Blocks.OfType<MarkdownBlock.Heading>(), static h => h.Level == 1);
        Assert.Single(doc.Blocks.OfType<MarkdownBlock.Heading>(), static h => h.Level == 2);
        Assert.Single(doc.Blocks.OfType<MarkdownBlock.Heading>(), static h => h.Level == 3);
        Assert.Single(doc.Blocks.OfType<MarkdownBlock.HorizontalRule>());

        List<MarkdownBlock.StyledText> paragraphs = doc.Blocks.OfType<MarkdownBlock.StyledText>().ToList();
        string entityLine = string.Concat(paragraphs[0].Spans.ToArray().Select(static s => s.Text));
        Assert.Contains("& < > \"", entityLine, StringComparison.Ordinal);
        Assert.Contains("{ }", entityLine, StringComparison.Ordinal);

        StyledSpan[] inlineSpans = paragraphs[1].Spans.ToArray();
        string nonItalic = string.Concat(inlineSpans.Where(static s => !s.Style.Flags.HasFlag(TextStyleFlags.Italic)).Select(static s => s.Text));
        Assert.Contains("foo_bar_baz", nonItalic, StringComparison.Ordinal);
        Assert.Contains("*escaped*", nonItalic, StringComparison.Ordinal);
        Assert.Contains(inlineSpans, static s => s.Text == "bolditalic" && s.Style.Flags.HasFlag(TextStyleFlags.Bold | TextStyleFlags.Italic));
        Assert.Contains(inlineSpans, static s => s.Text == "code ` with backtick" && s.Style.Foreground == ColorSlot.AccentCyan);

        Assert.Contains(doc.Links, static l => l.Url == "https://ref.example.com");
        Assert.Contains(doc.Links, static l => l.Url == "https://angle.example.com");
        Assert.Contains(doc.Links, static l => l.Url == "https://bare.example.com/path");
        Assert.Contains(doc.Blocks.OfType<MarkdownBlock.Image>(), static i => i.Source == "docs/a.png" && i.LinkTarget == "https://linked.example.com");

        // Task list checkbox must emit a single space before item text (not Markdig's double space).
        DocumentLayout layout = doc.CreateLayout(new DocumentLayoutOptions { MaxColumns = 100 });
        Assert.Contains(layout.Lines, static l => l.ExtractPlainText().Contains("[✓] Checked item", StringComparison.Ordinal));
        Assert.Contains(layout.Lines, static l => l.ExtractPlainText().Contains("[ ] Unchecked item", StringComparison.Ordinal));
    }

    [Fact]
    public void TablesCodeFencesNestedBlockquotesAndParallelLargeDocumentsWorkCorrectly()
    {
        string tableMd = """
            | Left | Center | Right |
            | :--- | :---: | ---: |
            | a \| b | mid | 42 |
            | short | longer cell | 1000 |
            """;

        IMarkdownDocument tDoc = _factory.Create(tableMd);
        Assert.Single(tDoc.Tables);
        MarkdownBlock.Table table = Assert.Single(tDoc.Blocks.OfType<MarkdownBlock.Table>());
        Assert.Equal([TableAlignment.Left, TableAlignment.Center, TableAlignment.Right], table.Alignments);
        Assert.Equal(3, table.Rows.Count);

        TableFormatResult fmt1 = tDoc.FormatTables();
        TableFormatResult fmt2 = _factory.Create(string.Join('\n', fmt1.FormattedLines)).FormatTables();
        Assert.False(fmt2.Changed);

        string bqMd = """
            > Level 1
            >
            > > Level 2
            > >
            > > ```csharp
            > > var x = 1;
            > > ```

                indented code line 1
                indented code line 2

            ~~~json
            {"k": true}
            ~~~
            """;

        List<MarkdownBlock.CodeFence> fences = _factory.Create(bqMd).Blocks.OfType<MarkdownBlock.CodeFence>().ToList();
        Assert.Equal(3, fences.Count);
        Assert.Equal(2, fences[0].BlockquoteDepth);
        Assert.Equal("csharp", fences[0].LanguageLabel);
        Assert.Equal("json", fences[2].LanguageLabel);

        // Large document exceeding parallel parse and layout thresholds (> 256 KB).
        string chunk = "# Heading\n\nSome **bold** text and [link](https://example.com).\n\n```csharp\npublic sealed class Foo { public int X => 42; }\n```\n\n| A | B |\n| --- | --- |\n| 1 | 2 |\n\n";
        string huge = string.Concat(Enumerable.Repeat(chunk, 3000));
        IMarkdownDocument hugeDoc = _factory.Create(huge);
        DocumentLayout hugeLayout = hugeDoc.CreateLayout(new DocumentLayoutOptions { MaxColumns = 100, UseScaledHeadings = true });

        Assert.Equal(3000, hugeDoc.Blocks.OfType<MarkdownBlock.Heading>().Count());
        Assert.Equal(3000, hugeDoc.Blocks.OfType<MarkdownBlock.CodeFence>().Count());
        Assert.Equal(3000, hugeLayout.CodeBlocks.Count);
        Assert.Equal(3000, hugeLayout.HeadingLineIndices.Count);
        Assert.True(hugeLayout.FindAdjacentHeading(500, forward: true) > 500);
        Assert.True(hugeLayout.FindAdjacentHeading(500, forward: false) < 500);
    }

    [Fact]
    public void InlineBadgesWordWrapPunctuationAndThemeSuffixesWorkCorrectly()
    {
        string md = """
            | Package | Status |
            | --- | --- |
            | Fuse | [![NuGet](https://img.shields.io/nuget/v/Fuse.svg)](https://www.nuget.org/packages/Fuse) |

            This sentence tests `#pragma warning disable`, bloated wrapper layers and punctuation attachment.

            ![Dark Banner](assets/dark.png#gh-dark-mode-only)

            ![Light Banner](assets/light.png#gh-light-mode-only)
            """;

        IMarkdownDocument doc = _factory.Create(md);
        DocumentLayout layout = doc.CreateLayout(new DocumentLayoutOptions { MaxColumns = 44 });

        InlineImageRegion badge = Assert.Single(layout.InlineImages);
        Assert.Equal("https://img.shields.io/nuget/v/Fuse.svg", badge.Source);
        Assert.Equal("https://www.nuget.org/packages/Fuse", badge.LinkTarget);
        Assert.Equal("NuGet", badge.AltText);

        // Verify punctuation immediately after inline code never wraps to start a new line.
        for (int i = 0; i < layout.Lines.Count; i++)
        {
            string plain = layout.Lines[i].ExtractPlainText();
            Assert.False(plain.StartsWith(", ", StringComparison.Ordinal), $"Orphan leading comma on line {i}: '{plain}'");
        }

        List<ImageRegion> images = layout.Images.ToList();
        Assert.Contains(images, static img => img.Source.Contains("dark.png", StringComparison.Ordinal) && img.ThemeVisibility == ImageThemeVisibility.DarkOnly);
        Assert.Contains(images, static img => img.Source.Contains("light.png", StringComparison.Ordinal) && img.ThemeVisibility == ImageThemeVisibility.LightOnly);
    }

    [Fact]
    public void AlertsFrontmatterFootnotesCheckboxesDiagramsMathHeadingsAndHtmlExportWork()
    {
        string md = """
            ---
            title: EscMark Spec
            status: Active
            ---

            # Overview Guide

            > [!NOTE]
            > Helpful note body.

            > [!WARNING]
            > Watch out for edge cases.

            > [!CAUTION]
            > Irreversible action.

            Paragraph with footnote[^fn1] and inline math $E = mc^2$ and $\alpha + \beta \leq \gamma$, plus prices $5 and $10.

            - [ ] Pending task
            - [x] Completed task

            ```mermaid
            graph TD
              A --> B
            ```

            $$
            x^2 + y^2 = z^2
            $$

            [^fn1]: Footnote explanation text.
            """;

        IMarkdownDocument doc = _factory.Create(md);
        DocumentLayout layout = doc.CreateLayout(new DocumentLayoutOptions { MaxColumns = 100, UseScaledHeadings = true });

        // Frontmatter parsed into a compact table.
        MarkdownBlock.Table frontmatter = Assert.Single(doc.Blocks.OfType<MarkdownBlock.Table>());
        Assert.Equal(2, frontmatter.Rows.Count);
        Assert.Equal("title", frontmatter.Rows[0].Cells[0].Spans.Span[0].Text);

        // GitHub Alerts parsed into CalloutRegion entries.
        Assert.Equal(3, layout.Callouts.Count);
        Assert.Equal(AlertKind.Note, layout.Callouts[0].Kind);
        Assert.Equal(AlertKind.Warning, layout.Callouts[1].Kind);
        Assert.Equal(AlertKind.Caution, layout.Callouts[2].Kind);

        // Footnotes linked and rendered at the bottom.
        string allPlain = string.Join('\n', layout.Lines.Select(static l => l.ExtractPlainText()));
        Assert.Contains("[1]", allPlain, StringComparison.Ordinal);
        Assert.Contains("Footnote explanation text.", allPlain, StringComparison.Ordinal);
        Assert.Contains(layout.Lines.SelectMany(static l => l.Spans.ToArray()), static s => s.Text == "[1]" && s.LinkTarget == "#fn-fn1");

        // Inline math converted to Unicode while currency values stay literal.
        Assert.Contains("E = mc\u00B2", allPlain, StringComparison.Ordinal);
        Assert.Contains("\u03B1 + \u03B2 \u2264 \u03B3", allPlain, StringComparison.Ordinal);
        Assert.Contains("$5 and $10", allPlain, StringComparison.Ordinal);

        // Task checkboxes recorded with accurate source coordinates.
        Assert.Equal(2, layout.TaskCheckboxes.Count);
        Assert.False(layout.TaskCheckboxes[0].IsChecked);
        Assert.True(layout.TaskCheckboxes[1].IsChecked);
        string pendingLine = doc.SourceLines[layout.TaskCheckboxes[0].SourceLine - 1];
        Assert.Equal(' ', pendingLine[layout.TaskCheckboxes[0].BracketContentOffset]);
        string doneLine = doc.SourceLines[layout.TaskCheckboxes[1].SourceLine - 1];
        Assert.Equal('x', doneLine[layout.TaskCheckboxes[1].BracketContentOffset]);

        // Mermaid and display math diagram regions.
        Assert.Equal(2, layout.Diagrams.Count);
        Assert.Equal(DiagramBlockKind.Mermaid, layout.Diagrams[0].Kind);
        Assert.Equal(DiagramBlockKind.MathDisplay, layout.Diagrams[1].Kind);
        Assert.Same(layout.Diagrams[0], layout.FindDiagram(layout.Diagrams[0].Id));

        // Document heading outline extraction.
        DocumentHeading heading = Assert.Single(layout.Headings);
        Assert.Equal(1, heading.Level);
        Assert.Equal("Overview Guide", heading.Title);
        Assert.Equal("overview-guide", heading.AnchorSlug);

        // Standalone HTML export with custom diagram SVG callback.
        string html = doc.ExportHtml(new HtmlExportOptions
        {
            Title = "Spec Export",
            IsDarkTheme = true,
            RenderDiagramSvg = static (kind, _) => kind == DiagramBlockKind.Mermaid ? "<svg data-kind=\"mermaid\"></svg>" : null,
        });
        Assert.Contains("<!DOCTYPE html>", html, StringComparison.Ordinal);
        Assert.Contains("data-theme=\"dark\"", html, StringComparison.Ordinal);
        Assert.Contains("<title>Spec Export</title>", html, StringComparison.Ordinal);
        Assert.Contains("<h1 id=\"overview-guide\">", html, StringComparison.Ordinal);
        Assert.Contains("<svg data-kind=\"mermaid\"></svg>", html, StringComparison.Ordinal);
        Assert.Contains("diagram-fallback", html, StringComparison.Ordinal);
        Assert.Contains("callout-note", html, StringComparison.Ordinal);
        Assert.Contains("callout-warning", html, StringComparison.Ordinal);
        Assert.Contains("callout-caution", html, StringComparison.Ordinal);
    }
}
