using EscMark.Html.Abstractions.Nodes;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Parsing.Html;

/// <summary>
/// Single source of truth mapping inline HTML element kinds to semantic Markdown <see cref="TextStyle"/> values,
/// shared by both HTML block projection and inline Markdown parsing.
/// </summary>
internal sealed class HtmlInlineStyleMapper
{
    public TextStyle DisclosureChevronStyle { get; } =
        new(ColorSlot.AccentBlue, Flags: TextStyleFlags.Bold | TextStyleFlags.NonSelectable);

    public TextStyle DisclosureTitleStyle { get; } =
        new(ColorSlot.ForegroundBright, Flags: TextStyleFlags.Bold);

    public TextStyle BadgePillStyle { get; } =
        new(ColorSlot.AccentBlue, ColorSlot.Surface, TextStyleFlags.Bold);

    public TextStyle KeycapStyle { get; } =
        new(ColorSlot.AccentCyan, ColorSlot.Surface, TextStyleFlags.Bold);

    public TextStyle MarkHighlightStyle { get; } =
        new(ColorSlot.ForegroundBright, ColorSlot.AccentOrange);

    public bool TryMapInlineStyle(HtmlTagKind tagKind, TextStyle current, out TextStyle mapped)
    {
        switch (tagKind)
        {
            case HtmlTagKind.Strong or HtmlTagKind.B:
                mapped = MergeStyle(current, MarkdownStyles.Bold);
                return true;

            case HtmlTagKind.Em or HtmlTagKind.I:
                mapped = MergeStyle(current, MarkdownStyles.Italic);
                return true;

            case HtmlTagKind.Code:
                mapped = MergeStyle(current, MarkdownStyles.InlineCode);
                return true;

            case HtmlTagKind.Kbd:
                mapped = MergeStyle(current, KeycapStyle);
                return true;

            case HtmlTagKind.Del or HtmlTagKind.S:
                mapped = MergeStyle(current, MarkdownStyles.Strikethrough);
                return true;

            case HtmlTagKind.U or HtmlTagKind.Ins:
                mapped = current.WithFlags(current.Flags | TextStyleFlags.Underline);
                return true;

            case HtmlTagKind.Mark:
                mapped = MarkHighlightStyle;
                return true;

            case HtmlTagKind.Sub or HtmlTagKind.Sup:
                mapped = current.WithForeground(ColorSlot.ForegroundSecondary);
                return true;

            default:
                mapped = current;
                return false;
        }
    }

    public TextStyle ApplyInlineStyle(HtmlTagKind tagKind, TextStyle current)
        => TryMapInlineStyle(tagKind, current, out TextStyle mapped) ? mapped : current;

    public TextStyle MergeStyle(TextStyle current, TextStyle added)
    {
        ColorSlot fg = added.Foreground != ColorSlot.ForegroundPrimary ? added.Foreground : current.Foreground;
        ColorSlot? bg = added.Background ?? current.Background;
        return new TextStyle(fg, bg, current.Flags | added.Flags);
    }
}
