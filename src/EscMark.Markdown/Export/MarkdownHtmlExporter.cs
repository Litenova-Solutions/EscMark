using System.Net;
using System.Text;
using EscMark.Markdown.Abstractions;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Parsing.Extensions;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Layout.Blocks;

namespace EscMark.Markdown.Export;

/// <summary>
/// Exports parsed <see cref="MarkdownBlock"/> sequences into a self-contained HTML5 document with responsive light/dark styling.
/// </summary>
internal sealed class MarkdownHtmlExporter
{
    internal string Export(IReadOnlyList<MarkdownBlock> blocks, HtmlExportOptions? options)
    {
        HtmlExportOptions opts = options ?? new HtmlExportOptions();
        string title = string.IsNullOrWhiteSpace(opts.Title) ? "EscMark Document" : opts.Title;

        StringBuilder sb = new(Math.Max(1024, blocks.Count * 128));
        sb.AppendLine("<!DOCTYPE html>");
        sb.Append("<html lang=\"en\" data-theme=\"");
        sb.Append(opts.IsDarkTheme ? "dark" : "light");
        sb.AppendLine("\">");
        sb.AppendLine("<head>");
        sb.AppendLine("  <meta charset=\"utf-8\">");
        sb.AppendLine("  <meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
        sb.Append("  <title>");
        AppendEncoded(sb, title);
        sb.AppendLine("</title>");
        sb.AppendLine("  <style>");
        AppendStylesheet(sb);
        sb.AppendLine("  </style>");
        sb.AppendLine("</head>");
        sb.AppendLine("<body>");
        sb.AppendLine("<article class=\"markdown-body\">");

        for (int i = 0; i < blocks.Count; i++)
        {
            RenderBlock(sb, blocks[i], opts);
        }

        sb.AppendLine("</article>");
        sb.AppendLine("</body>");
        sb.AppendLine("</html>");
        return sb.ToString();
    }

    private static void RenderBlock(StringBuilder sb, MarkdownBlock block, HtmlExportOptions options)
    {
        switch (block)
        {
            case MarkdownBlock.BlankLine:
                break;

            case MarkdownBlock.HorizontalRule:
                sb.AppendLine("<hr>");
                break;

            case MarkdownBlock.Heading heading:
            {
                string tag = $"h{Math.Clamp((int)heading.Level, 1, 6)}";
                string plain = ExtractPlain(heading.Spans.Span);
                string slug = HeadingSlugifier.Slugify(plain);
                sb.Append('<').Append(tag);
                if (slug.Length > 0)
                {
                    sb.Append(" id=\"").Append(slug).Append('"');
                }

                AppendAlignStyle(sb, heading.Centered ? TextAlignment.Center : heading.Alignment);
                sb.Append('>');
                RenderSpans(sb, heading.Spans.Span, heading.InlineImages);
                sb.Append("</").Append(tag).AppendLine(">");
                break;
            }

            case MarkdownBlock.StyledText text:
            {
                sb.Append("<p");
                AppendAlignStyle(sb, text.Centered ? TextAlignment.Center : text.Alignment);
                sb.Append('>');
                RenderSpans(sb, text.Spans.Span, text.InlineImages);
                sb.AppendLine("</p>");
                break;
            }

            case MarkdownBlock.CodeFence code:
            {
                sb.Append("<pre><code");
                if (!string.IsNullOrEmpty(code.LanguageLabel))
                {
                    sb.Append(" class=\"language-");
                    AppendEncoded(sb, code.LanguageLabel);
                    sb.Append('"');
                }

                sb.Append('>');
                ReadOnlySpan<StyledTextRow> rows = code.Lines.Span;
                if (rows.Length > 0)
                {
                    for (int r = 0; r < rows.Length; r++)
                    {
                        if (r > 0)
                        {
                            sb.Append('\n');
                        }

                        RenderSpans(sb, rows[r].Spans.Span, []);
                    }
                }
                else
                {
                    AppendEncoded(sb, code.RawCode);
                }

                sb.AppendLine("</code></pre>");
                break;
            }

            case MarkdownBlock.Diagram diagram:
            {
                string? svg = options.RenderDiagramSvg?.Invoke(diagram.Kind, diagram.RawSource);
                if (!string.IsNullOrWhiteSpace(svg))
                {
                    sb.Append("<figure class=\"diagram diagram-");
                    sb.Append(diagram.Kind == DiagramBlockKind.Mermaid ? "mermaid" : "math");
                    sb.AppendLine("\">");
                    sb.AppendLine(svg);
                    sb.AppendLine("</figure>");
                }
                else
                {
                    sb.Append("<pre class=\"diagram-fallback\"><code class=\"language-");
                    AppendEncoded(sb, diagram.LanguageLabel);
                    sb.Append("\">");
                    AppendEncoded(sb, diagram.RawSource);
                    sb.AppendLine("</code></pre>");
                }

                break;
            }

            case MarkdownBlock.Table table:
                RenderTable(sb, table);
                break;

            case MarkdownBlock.Image image:
                RenderImage(sb, image);
                break;

            case MarkdownBlock.ImageStrip strip:
                RenderImageStrip(sb, strip);
                break;

            case MarkdownBlock.DetailsStart detailsStart:
                sb.Append("<details");
                if (detailsStart.IsInitiallyOpen)
                {
                    sb.Append(" open");
                }

                sb.AppendLine(">");
                sb.Append("<summary>");
                RenderSpans(sb, detailsStart.SummarySpans.Span, detailsStart.InlineImages);
                sb.AppendLine("</summary>");
                break;

            case MarkdownBlock.DetailsEnd:
                sb.AppendLine("</details>");
                break;

            case MarkdownBlock.CalloutStart calloutStart:
                sb.Append("<div class=\"callout callout-");
                sb.Append(calloutStart.Kind.ToString().ToLowerInvariant());
                sb.AppendLine("\">");
                break;

            case MarkdownBlock.CalloutEnd:
                sb.AppendLine("</div>");
                break;
        }
    }

    private static void RenderTable(StringBuilder sb, MarkdownBlock.Table table)
    {
        if (table.Rows.Count == 0)
        {
            return;
        }

        sb.AppendLine("<table>");
        for (int r = 0; r < table.Rows.Count; r++)
        {
            if (r == 0)
            {
                sb.AppendLine("<thead>");
            }
            else if (r == 1)
            {
                sb.AppendLine("<tbody>");
            }

            sb.Append("<tr>");
            TableRow row = table.Rows[r];
            string cellTag = r == 0 ? "th" : "td";
            for (int c = 0; c < row.Cells.Count; c++)
            {
                TableCell cell = row.Cells[c];
                sb.Append('<').Append(cellTag);
                if (cell.ColSpan > 1)
                {
                    sb.Append(" colspan=\"").Append(cell.ColSpan).Append('"');
                }

                if (c < table.Alignments.Count && table.Alignments[c] != TableAlignment.Left)
                {
                    sb.Append(" style=\"text-align:");
                    sb.Append(table.Alignments[c] == TableAlignment.Center ? "center" : "right");
                    sb.Append('"');
                }

                sb.Append('>');
                RenderSpans(sb, cell.Spans.Span, cell.InlineImages);
                sb.Append("</").Append(cellTag).Append('>');
            }

            sb.AppendLine("</tr>");
            if (r == 0)
            {
                sb.AppendLine("</thead>");
            }
        }

        if (table.Rows.Count > 1)
        {
            sb.AppendLine("</tbody>");
        }

        sb.AppendLine("</table>");
    }

    private static void RenderImage(StringBuilder sb, MarkdownBlock.Image image)
    {
        sb.Append("<p");
        AppendAlignStyle(sb, image.Centered ? TextAlignment.Center : image.Alignment);
        sb.Append('>');

        if (!string.IsNullOrWhiteSpace(image.LinkTarget))
        {
            sb.Append("<a href=\"");
            AppendEncoded(sb, image.LinkTarget);
            sb.Append("\">");
        }

        sb.Append("<img src=\"");
        AppendEncoded(sb, image.Source);
        sb.Append("\" alt=\"");
        AppendEncoded(sb, image.AltText);
        sb.Append('"');

        if (image.PreferredWidthPx is { } w)
        {
            sb.Append(" width=\"").Append(w).Append('"');
        }
        else if (image.WidthPercent is { } wp)
        {
            sb.Append(" style=\"width:").Append(wp).Append("%\"");
        }

        if (image.PreferredHeightPx is { } h)
        {
            sb.Append(" height=\"").Append(h).Append('"');
        }

        sb.Append('>');

        if (!string.IsNullOrWhiteSpace(image.LinkTarget))
        {
            sb.Append("</a>");
        }

        sb.AppendLine("</p>");
    }

    private static void RenderImageStrip(StringBuilder sb, MarkdownBlock.ImageStrip strip)
    {
        sb.Append("<div class=\"image-strip\"");
        AppendAlignStyle(sb, strip.Centered ? TextAlignment.Center : TextAlignment.Left);
        sb.Append('>');

        for (int i = 0; i < strip.Items.Count; i++)
        {
            ImageStripItem item = strip.Items[i];
            if (!string.IsNullOrWhiteSpace(item.LinkTarget))
            {
                sb.Append("<a href=\"");
                AppendEncoded(sb, item.LinkTarget);
                sb.Append("\">");
            }

            sb.Append("<img src=\"");
            AppendEncoded(sb, item.Source);
            sb.Append("\" alt=\"");
            AppendEncoded(sb, item.AltText);
            sb.Append('"');
            if (item.PreferredWidthPx is { } w)
            {
                sb.Append(" width=\"").Append(w).Append('"');
            }
            else if (item.WidthPercent is { } wp)
            {
                sb.Append(" style=\"width:").Append(wp).Append("%\"");
            }

            if (item.PreferredHeightPx is { } h)
            {
                sb.Append(" height=\"").Append(h).Append('"');
            }

            sb.Append('>');
            if (!string.IsNullOrWhiteSpace(item.LinkTarget))
            {
                sb.Append("</a>");
            }
        }

        sb.AppendLine("</div>");
    }

    private static void RenderSpans(StringBuilder sb, ReadOnlySpan<StyledSpan> spans, IReadOnlyList<InlineImageEntry> inlineImages)
    {
        int imgIdx = 0;
        for (int i = 0; i < spans.Length; i++)
        {
            StyledSpan span = spans[i];
            if (span.Style.Flags.HasFlag(TextStyleFlags.InlineImage) && imgIdx < inlineImages.Count)
            {
                InlineImageEntry img = inlineImages[imgIdx++];
                if (!string.IsNullOrWhiteSpace(img.LinkTarget))
                {
                    sb.Append("<a href=\"");
                    AppendEncoded(sb, img.LinkTarget);
                    sb.Append("\">");
                }

                sb.Append("<img src=\"");
                AppendEncoded(sb, img.Source);
                sb.Append("\" alt=\"");
                AppendEncoded(sb, img.AltText);
                sb.Append('"');
                if (img.PreferredWidthPx is { } w)
                {
                    sb.Append(" width=\"").Append(w).Append('"');
                }

                if (img.PreferredHeightPx is { } h)
                {
                    sb.Append(" height=\"").Append(h).Append('"');
                }

                sb.Append('>');
                if (!string.IsNullOrWhiteSpace(img.LinkTarget))
                {
                    sb.Append("</a>");
                }

                continue;
            }

            bool isCode = span.Style.Background == ColorSlot.Surface && !span.Style.Flags.HasFlag(TextStyleFlags.InlineImage);
            bool hasLink = !string.IsNullOrWhiteSpace(span.LinkTarget);
            bool isBold = span.Style.Flags.HasFlag(TextStyleFlags.Bold);
            bool isItalic = span.Style.Flags.HasFlag(TextStyleFlags.Italic);
            bool isStrike = span.Style.Flags.HasFlag(TextStyleFlags.Strikethrough);

            if (hasLink)
            {
                sb.Append("<a href=\"");
                AppendEncoded(sb, span.LinkTarget ?? string.Empty);
                sb.Append("\">");
            }

            if (isCode) sb.Append("<code>");
            if (isBold) sb.Append("<strong>");
            if (isItalic) sb.Append("<em>");
            if (isStrike) sb.Append("<del>");

            AppendEncoded(sb, span.Text);

            if (isStrike) sb.Append("</del>");
            if (isItalic) sb.Append("</em>");
            if (isBold) sb.Append("</strong>");
            if (isCode) sb.Append("</code>");
            if (hasLink) sb.Append("</a>");
        }
    }

    private static string ExtractPlain(ReadOnlySpan<StyledSpan> spans)
    {
        if (spans.IsEmpty)
        {
            return string.Empty;
        }

        StringBuilder sb = new();
        for (int i = 0; i < spans.Length; i++)
        {
            sb.Append(spans[i].TextSpan);
        }

        return sb.ToString();
    }

    private static void AppendAlignStyle(StringBuilder sb, TextAlignment alignment)
    {
        if (alignment == TextAlignment.Center)
        {
            sb.Append(" style=\"text-align:center\"");
        }
        else if (alignment == TextAlignment.Right)
        {
            sb.Append(" style=\"text-align:right\"");
        }
    }

    private static void AppendEncoded(StringBuilder sb, string text)
    {
        sb.Append(WebUtility.HtmlEncode(text));
    }

    private static void AppendStylesheet(StringBuilder sb)
    {
        sb.AppendLine("    :root { --bg: #ffffff; --fg: #1f2328; --muted: #656d76; --border: #d0d7de; --surface: #f6f8fa; --accent: #0969da; }");
        sb.AppendLine("    html[data-theme=\"dark\"] { --bg: #0d1117; --fg: #e6edf3; --muted: #8b949e; --border: #30363d; --surface: #161b22; --accent: #58a6ff; }");
        sb.AppendLine("    body { margin: 0; padding: 2rem 1rem; background: var(--bg); color: var(--fg); font: 16px/1.6 -apple-system, BlinkMacSystemFont, \"Segoe UI\", Helvetica, Arial, sans-serif; }");
        sb.AppendLine("    .markdown-body { max-width: 920px; margin: 0 auto; }");
        sb.AppendLine("    a { color: var(--accent); text-decoration: none; }");
        sb.AppendLine("    a:hover { text-decoration: underline; }");
        sb.AppendLine("    code, pre { font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace; background: var(--surface); border-radius: 6px; }");
        sb.AppendLine("    code { padding: 0.15em 0.35em; font-size: 0.9em; }");
        sb.AppendLine("    pre { padding: 1rem; overflow-x: auto; border: 1px solid var(--border); }");
        sb.AppendLine("    pre code { padding: 0; background: transparent; }");
        sb.AppendLine("    table { border-collapse: collapse; width: 100%; margin: 1rem 0; }");
        sb.AppendLine("    th, td { border: 1px solid var(--border); padding: 0.45rem 0.75rem; }");
        sb.AppendLine("    th { background: var(--surface); font-weight: 600; }");
        sb.AppendLine("    hr { border: 0; border-top: 1px solid var(--border); margin: 1.5rem 0; }");
        sb.AppendLine("    img { max-width: 100%; height: auto; vertical-align: middle; }");
        sb.AppendLine("    .image-strip { display: flex; flex-wrap: wrap; gap: 0.5rem; align-items: center; margin: 1rem 0; }");
        sb.AppendLine("    details { border: 1px solid var(--border); border-radius: 6px; padding: 0.6rem 1rem; margin: 1rem 0; }");
        sb.AppendLine("    summary { cursor: pointer; font-weight: 600; }");
        sb.AppendLine("    .callout { border-left: 4px solid var(--accent); background: var(--surface); padding: 0.75rem 1rem; margin: 1rem 0; border-radius: 0 6px 6px 0; }");
        sb.AppendLine("    .callout-tip { border-left-color: #1a7f37; }");
        sb.AppendLine("    .callout-important { border-left-color: #8250df; }");
        sb.AppendLine("    .callout-warning { border-left-color: #9a6700; }");
        sb.AppendLine("    .callout-caution { border-left-color: #cf222e; }");
    }
}
