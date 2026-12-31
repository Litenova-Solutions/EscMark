namespace EscMark.Markdown.Abstractions.Styling;

/// <summary>
/// Typographic and decoration attributes applied to a styled text span.
/// </summary>
[Flags]
public enum TextStyleFlags : byte
{
    /// <summary>No extra attributes.</summary>
    None = 0,

    /// <summary>Bold font weight.</summary>
    Bold = 1 << 0,

    /// <summary>Italic slant.</summary>
    Italic = 1 << 1,

    /// <summary>Underline stroke beneath the baseline.</summary>
    Underline = 1 << 2,

    /// <summary>Strikethrough line across the x-height.</summary>
    Strikethrough = 1 << 3,

    /// <summary>Swaps foreground and background colors when painted.</summary>
    Reversed = 1 << 4,

    /// <summary>Decorative layout chrome (borders, dividers, blockquote bars, list markers, alignment padding) excluded from text selection.</summary>
    NonSelectable = 1 << 5,

    /// <summary>Atomic inline image or linked badge placeholder span mapped to an <c>InlineImageRegion</c>.</summary>
    InlineImage = 1 << 6,

    /// <summary>Interactive GFM task list checkbox marker span mapped to a <c>TaskCheckboxRegion</c>.</summary>
    TaskCheckbox = 1 << 7,
}
