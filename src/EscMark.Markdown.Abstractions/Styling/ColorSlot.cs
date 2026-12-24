namespace EscMark.Markdown.Abstractions.Styling;

/// <summary>
/// Semantic color slots used to style parsed Markdown documents, syntax tokens, and inline surfaces.
/// </summary>
public enum ColorSlot : byte
{
    /// <summary>Outer background canvas color.</summary>
    Canvas = 0,

    /// <summary>Primary document background color.</summary>
    Background = 1,

    /// <summary>Elevated surface color for inline code spans and subtle panels.</summary>
    Surface = 2,

    /// <summary>Primary readable prose foreground color.</summary>
    ForegroundPrimary = 3,

    /// <summary>High-contrast foreground color for emphasized text.</summary>
    ForegroundBright = 4,

    /// <summary>Secondary foreground color for supporting metadata and documentation tags.</summary>
    ForegroundSecondary = 5,

    /// <summary>Muted foreground color for comments, delimiters, and secondary annotations.</summary>
    ForegroundMuted = 6,

    /// <summary>Low-contrast foreground color for line-number gutters.</summary>
    GutterText = 7,

    /// <summary>Cyan accent for types, interfaces, numbers, inline code, and table headers.</summary>
    AccentCyan = 8,

    /// <summary>Green accent for strings, headings, and diff additions.</summary>
    AccentGreen = 9,

    /// <summary>Orange accent for keywords, list markers, and escape sequences.</summary>
    AccentOrange = 10,

    /// <summary>Blue accent for hyperlinks, headings, and method identifiers.</summary>
    AccentBlue = 11,

    /// <summary>Purple accent for properties, attributes, directives, and headings.</summary>
    AccentPurple = 12,

    /// <summary>Yellow accent for type names and search highlights.</summary>
    AccentYellow = 13,

    /// <summary>Red accent for errors, warnings, and diff deletions.</summary>
    AccentRed = 14,

    /// <summary>Border color for tables, code block frames, and horizontal rules.</summary>
    Border = 15,

    /// <summary>Background fill color for selected text or rows.</summary>
    SelectionBackground = 16,

    /// <summary>Foreground color for selected text or rows.</summary>
    SelectionForeground = 17,

    /// <summary>Background color for active highlights or cursors.</summary>
    HighlightBackground = 18,

    /// <summary>Foreground color for active highlights or cursors.</summary>
    HighlightForeground = 19,
}
