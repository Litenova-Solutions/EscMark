namespace EscMark.Workbench.Abstractions.Input;

/// <summary>
/// System mouse cursor shape requested by the active hover target.
/// </summary>
public enum PointerCursor : byte
{
    /// <summary>Standard pointer arrow.</summary>
    Arrow = 0,

    /// <summary>Text selection I-beam.</summary>
    TextBeam = 1,

    /// <summary>Clickable hyperlink hand.</summary>
    Hand = 2,

    /// <summary>Horizontal split divider resize cursor.</summary>
    ResizeHorizontal = 3,

    /// <summary>Vertical split divider resize cursor.</summary>
    ResizeVertical = 4,

    /// <summary>Four-way pan/move cursor inside draggable viewports such as the Image Viewer.</summary>
    Move = 5,
}
