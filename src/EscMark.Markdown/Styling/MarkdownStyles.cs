using EscMark.Markdown.Abstractions.Parsing.Extensions;
using EscMark.Markdown.Abstractions.Styling;

namespace EscMark.Markdown.Styling;

/// <summary>
/// Single source of truth for semantic Markdown text styles shared by parsing and editor highlighting.
/// </summary>
internal static class MarkdownStyles
{
    internal static TextStyle Plain { get; } = new(ColorSlot.ForegroundPrimary);

    internal static TextStyle Marker { get; } = new(ColorSlot.ForegroundMuted);

    internal static TextStyle Heading1 { get; } = new(ColorSlot.AccentBlue, Flags: TextStyleFlags.Bold);

    internal static TextStyle Heading2 { get; } = new(ColorSlot.AccentGreen, Flags: TextStyleFlags.Bold);

    internal static TextStyle Heading3 { get; } = new(ColorSlot.AccentOrange, Flags: TextStyleFlags.Bold);

    internal static TextStyle Heading4 { get; } = new(ColorSlot.AccentPurple, Flags: TextStyleFlags.Bold);

    internal static TextStyle Bold { get; } = new(ColorSlot.ForegroundBright, Flags: TextStyleFlags.Bold);

    internal static TextStyle Italic { get; } = new(ColorSlot.ForegroundPrimary, Flags: TextStyleFlags.Italic);

    internal static TextStyle Strikethrough { get; } = new(ColorSlot.ForegroundMuted, Flags: TextStyleFlags.Strikethrough);

    internal static TextStyle InlineCode { get; } = new(ColorSlot.AccentCyan, ColorSlot.Surface);

    internal static TextStyle LinkLabel { get; } = new(ColorSlot.AccentPurple);

    internal static TextStyle LinkUrl { get; } = new(ColorSlot.AccentBlue, Flags: TextStyleFlags.Underline);

    internal static TextStyle ListMarker { get; } = new(ColorSlot.AccentOrange, Flags: TextStyleFlags.Bold | TextStyleFlags.NonSelectable);

    internal static TextStyle CheckedTask { get; } = new(ColorSlot.AccentGreen, Flags: TextStyleFlags.Bold | TextStyleFlags.NonSelectable | TextStyleFlags.TaskCheckbox);

    internal static TextStyle UncheckedTask { get; } = new(ColorSlot.ForegroundMuted, Flags: TextStyleFlags.NonSelectable | TextStyleFlags.TaskCheckbox);

    internal static TextStyle BlockquoteBar { get; } = new(ColorSlot.AccentCyan, Flags: TextStyleFlags.NonSelectable);

    internal static TextStyle Fence { get; } = new(ColorSlot.ForegroundMuted);

    internal static TextStyle FenceLanguage { get; } = new(ColorSlot.AccentCyan);

    internal static TextStyle TableHeader { get; } = new(ColorSlot.AccentCyan, Flags: TextStyleFlags.Bold);

    internal static TextStyle TablePipe { get; } = new(ColorSlot.AccentBlue);

    internal static TextStyle TableDelimiter { get; } = new(ColorSlot.ForegroundMuted);

    internal static TextStyle Border { get; } = new(ColorSlot.Border, Flags: TextStyleFlags.NonSelectable);

    internal static TextStyle NonSelectablePadding { get; } = new(ColorSlot.ForegroundPrimary, Flags: TextStyleFlags.NonSelectable);

    internal static TextStyle ImageAlt { get; } = new(ColorSlot.ForegroundMuted, Flags: TextStyleFlags.Italic);

    internal static TextStyle RawHtml { get; } = new(ColorSlot.ForegroundMuted);

    internal static TextStyle ForHeadingLevel(int level) => level switch
    {
        1 => Heading1,
        2 => Heading2,
        3 => Heading3,
        _ => Heading4,
    };

    internal static TextStyle ForAlertKind(AlertKind kind) => kind switch
    {
        AlertKind.Tip => new TextStyle(ColorSlot.AccentGreen, Flags: TextStyleFlags.Bold),
        AlertKind.Important => new TextStyle(ColorSlot.AccentPurple, Flags: TextStyleFlags.Bold),
        AlertKind.Warning => new TextStyle(ColorSlot.AccentOrange, Flags: TextStyleFlags.Bold),
        AlertKind.Caution => new TextStyle(ColorSlot.AccentRed, Flags: TextStyleFlags.Bold),
        _ => new TextStyle(ColorSlot.AccentBlue, Flags: TextStyleFlags.Bold),
    };

    internal static string AlertTitle(AlertKind kind) => kind switch
    {
        AlertKind.Tip => "Tip",
        AlertKind.Important => "Important",
        AlertKind.Warning => "Warning",
        AlertKind.Caution => "Caution",
        _ => "Note",
    };
}
