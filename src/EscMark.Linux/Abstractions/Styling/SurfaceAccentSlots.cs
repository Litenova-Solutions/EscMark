using EscMark.Markdown.Abstractions.Styling;

namespace EscMark.Linux.Abstractions.Styling;

/// <summary>
/// Semantic chrome color slots supplied by an <see cref="ISurfaceStyle"/> so painters stay free of style branches.
/// </summary>
internal readonly record struct SurfaceAccentSlots
{
    /// <summary>Foreground slot for active toggle and segmented controls at rest.</summary>
    public required ColorSlot ActiveControlForeground { get; init; }

    /// <summary>Foreground slot for active toggle and segmented controls while hovered.</summary>
    public required ColorSlot ActiveControlHoverForeground { get; init; }

    /// <summary>Foreground slot for modal dialog header titles.</summary>
    public required ColorSlot ModalTitle { get; init; }

    /// <summary>Background fill slot for highlighted popup menu items and open menu triggers.</summary>
    public required ColorSlot MenuHighlightBackground { get; init; }

    /// <summary>Foreground slot for highlighted popup menu items and open menu triggers.</summary>
    public required ColorSlot MenuHighlightForeground { get; init; }

    /// <summary>Foreground slot for checked menu indicators when not hovered.</summary>
    public required ColorSlot MenuCheck { get; init; }

    /// <summary>Border and caret slot for focused text inputs such as the Find Bar.</summary>
    public required ColorSlot InputFocusBorder { get; init; }

    /// <summary>Foreground and marker slot for the active document row in the file tree.</summary>
    public required ColorSlot ActiveItemIndicator { get; init; }

    /// <summary>Foreground slot for directory rows in the file tree.</summary>
    public required ColorSlot DirectoryItemForeground { get; init; }

    /// <summary>Background fill slot for the focused selected row in file trees and command lists.</summary>
    public required ColorSlot FocusedRowBackground { get; init; }

    /// <summary>Foreground slot for the focused selected row in file trees and command lists.</summary>
    public required ColorSlot FocusedRowForeground { get; init; }

    /// <summary>Default accented chrome slots shared by Flat, ClassicTui, and Islands styles.</summary>
    public static SurfaceAccentSlots Default { get; } = new()
    {
        ActiveControlForeground = ColorSlot.AccentBlue,
        ActiveControlHoverForeground = ColorSlot.SelectionForeground,
        ModalTitle = ColorSlot.AccentBlue,
        MenuHighlightBackground = ColorSlot.SelectionBackground,
        MenuHighlightForeground = ColorSlot.SelectionForeground,
        MenuCheck = ColorSlot.AccentBlue,
        InputFocusBorder = ColorSlot.AccentBlue,
        ActiveItemIndicator = ColorSlot.AccentCyan,
        DirectoryItemForeground = ColorSlot.AccentBlue,
        FocusedRowBackground = ColorSlot.SelectionBackground,
        FocusedRowForeground = ColorSlot.SelectionForeground,
    };

    /// <summary>Monochrome neutral chrome slots used by the shadcn/ui surface style.</summary>
    public static SurfaceAccentSlots Monochrome { get; } = new()
    {
        ActiveControlForeground = ColorSlot.ForegroundBright,
        ActiveControlHoverForeground = ColorSlot.ForegroundBright,
        ModalTitle = ColorSlot.ForegroundBright,
        MenuHighlightBackground = ColorSlot.Surface,
        MenuHighlightForeground = ColorSlot.ForegroundBright,
        MenuCheck = ColorSlot.ForegroundPrimary,
        InputFocusBorder = ColorSlot.ForegroundPrimary,
        ActiveItemIndicator = ColorSlot.ForegroundBright,
        DirectoryItemForeground = ColorSlot.ForegroundSecondary,
        FocusedRowBackground = ColorSlot.Surface,
        FocusedRowForeground = ColorSlot.ForegroundBright,
    };
}
