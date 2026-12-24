namespace EscMark.Workbench.Abstractions.Views.Document;

/// <summary>
/// Specifies how cursor movement updates the active selection in an editing text buffer.
/// </summary>
public enum SelectionMode : byte
{
    /// <summary>Clears any active selection and moves only the cursor.</summary>
    None = 0,

    /// <summary>Extends a contiguous linear stream selection from the anchor to the target position.</summary>
    Linear = 1,

    /// <summary>Extends a rectangular column box selection from the anchor to the target position.</summary>
    Box = 2,
}
