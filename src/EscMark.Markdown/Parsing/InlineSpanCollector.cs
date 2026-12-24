using System.Text;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Styling;
using Markdig.Extensions.TaskLists;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace EscMark.Markdown.Parsing;

/// <summary>
/// Converts Markdig inline AST trees into styled span sequences while tracking source ranges and hyperlinks.
/// </summary>
internal sealed class InlineSpanCollector
{
    private readonly string _source;
    private readonly DocumentLinkCollector _links;

    public InlineSpanCollector(string source, DocumentLinkCollector links)
    {
        _source = source;
        _links = links;
    }

    internal void RegisterLink(string displayText, string url)
        => _links.Add(displayText, url);

    internal void Collect(ContainerInline? container, TextStyle currentStyle, string? linkTarget, List<StyledSpan> destination)
    {
        List<List<StyledSpan>> lines = [destination];
        CollectMultiline(container, currentStyle, linkTarget, lines);
    }

    internal void CollectMultiline(
        ContainerInline? container,
        TextStyle currentStyle,
        string? linkTarget,
        List<List<StyledSpan>> lines)
    {
        if (container is null)
        {
            return;
        }

        foreach (Inline inline in container)
        {
            CollectInline(inline, currentStyle, linkTarget, lines);
        }
    }

    private void CollectInline(Inline inline, TextStyle currentStyle, string? linkTarget, List<List<StyledSpan>> lines)
    {
        switch (inline)
        {
            case LiteralInline literal:
                AppendLiteral(literal, currentStyle, linkTarget, lines[^1]);
                break;
            case CodeInline code:
                AppendCode(code, currentStyle, linkTarget, lines[^1]);
                break;
            case LineBreakInline lineBreak:
                AppendLineBreak(lineBreak, currentStyle, linkTarget, lines);
                break;
            case EmphasisInline emphasis:
                CollectMultiline(emphasis, MergeStyle(currentStyle, ResolveEmphasisStyle(emphasis)), linkTarget, lines);
                break;
            case LinkInline link:
                AppendLinkOrImage(link, currentStyle, lines);
                break;
            case AutolinkInline autolink:
                AppendAutolink(autolink, currentStyle, lines[^1]);
                break;
            case TaskList taskList:
                lines[^1].Add(taskList.Checked
                    ? new StyledSpan("[✓] ", MarkdownStyles.CheckedTask)
                    : new StyledSpan("[ ] ", MarkdownStyles.UncheckedTask));
                break;
            case HtmlInline htmlInline:
                lines[^1].Add(new StyledSpan(htmlInline.Tag, MarkdownStyles.RawHtml, linkTarget, ToSourceRange(htmlInline.Span)));
                break;
            case ContainerInline nested:
                CollectMultiline(nested, currentStyle, linkTarget, lines);
                break;
        }
    }

    private static void AppendLiteral(LiteralInline literal, TextStyle style, string? linkTarget, List<StyledSpan> line)
    {
        string text = literal.Content.ToString();
        if (text.Length > 0)
        {
            line.Add(new StyledSpan(text, style, linkTarget, ToSourceRange(literal.Span)));
        }
    }

    private void AppendCode(CodeInline code, TextStyle style, string? linkTarget, List<StyledSpan> line)
    {
        SourceRange? src = ResolveInnerSourceSpan(code.Span, code.Content, code.DelimiterCount);
        line.Add(new StyledSpan(code.Content, MergeStyle(style, MarkdownStyles.InlineCode), linkTarget, src));
    }

    private static void AppendLineBreak(LineBreakInline lineBreak, TextStyle style, string? linkTarget, List<List<StyledSpan>> lines)
    {
        if (lineBreak.IsHard)
        {
            lines.Add([]);
        }
        else
        {
            lines[^1].Add(new StyledSpan(" ", style, linkTarget, ToSourceRange(lineBreak.Span)));
        }
    }

    private void AppendLinkOrImage(LinkInline link, TextStyle currentStyle, List<List<StyledSpan>> lines)
    {
        string url = link.Url ?? string.Empty;
        string label = ExtractInlineText(link);
        if (link.IsImage)
        {
            string alt = string.IsNullOrWhiteSpace(label) ? url : label;
            lines[^1].Add(new StyledSpan($"[image: {alt}]", MarkdownStyles.ImageAlt, url.Length > 0 ? url : null, ToSourceRange(link.Span)));
            return;
        }

        TextStyle effectiveLink = MergeStyle(currentStyle, MarkdownStyles.LinkUrl);
        _links.Add(label, url);

        if (link.FirstChild is not null)
        {
            CollectMultiline(link, effectiveLink, url.Length > 0 ? url : null, lines);
        }
        else if (url.Length > 0)
        {
            lines[^1].Add(new StyledSpan(url, effectiveLink, url, ToSourceRange(link.Span)));
        }
    }

    private void AppendAutolink(AutolinkInline autolink, TextStyle currentStyle, List<StyledSpan> line)
    {
        string autoUrl = autolink.Url;
        _links.Add(autoUrl, autoUrl);
        SourceRange? src = ResolveInnerSourceSpan(autolink.Span, autoUrl, fallbackPrefixOffset: 0);
        line.Add(new StyledSpan(autoUrl, MergeStyle(currentStyle, MarkdownStyles.LinkUrl), autoUrl, src));
    }

    private SourceRange? ResolveInnerSourceSpan(SourceSpan outerSpan, string innerText, int fallbackPrefixOffset)
    {
        if (outerSpan.IsEmpty || outerSpan.Start < 0 || outerSpan.Start >= _source.Length)
        {
            return null;
        }

        int available = Math.Min(outerSpan.Length, _source.Length - outerSpan.Start);
        if (available <= 0)
        {
            return null;
        }

        if (innerText.Length > 0)
        {
            int found = _source.AsSpan(outerSpan.Start, available).IndexOf(innerText.AsSpan(), StringComparison.Ordinal);
            if (found >= 0)
            {
                return new SourceRange(outerSpan.Start + found, innerText.Length);
            }
        }

        int fallbackStart = Math.Min(_source.Length, outerSpan.Start + fallbackPrefixOffset);
        int fallbackLen = Math.Max(0, Math.Min(innerText.Length, _source.Length - fallbackStart));
        return new SourceRange(fallbackStart, fallbackLen);
    }

    private static SourceRange? ToSourceRange(SourceSpan span)
        => span.IsEmpty ? null : new SourceRange(span.Start, span.Length);

    private static TextStyle ResolveEmphasisStyle(EmphasisInline emphasis) => emphasis.DelimiterChar switch
    {
        '~' => MarkdownStyles.Strikethrough,
        _ when emphasis.DelimiterCount >= 2 => MarkdownStyles.Bold,
        _ => MarkdownStyles.Italic,
    };

    private static TextStyle MergeStyle(TextStyle outer, TextStyle inner)
    {
        ColorSlot fg = inner.Foreground == ColorSlot.ForegroundPrimary ? outer.Foreground : inner.Foreground;
        return new TextStyle(fg, inner.Background ?? outer.Background, outer.Flags | inner.Flags);
    }

    internal static string ExtractInlineText(ContainerInline container)
    {
        StringBuilder sb = new();
        foreach (Inline child in container)
        {
            switch (child)
            {
                case LiteralInline lit:
                    sb.Append(lit.Content.AsSpan());
                    break;
                case CodeInline code:
                    sb.Append(code.Content);
                    break;
                case ContainerInline nested:
                    sb.Append(ExtractInlineText(nested));
                    break;
            }
        }

        return sb.ToString().Trim();
    }
}
