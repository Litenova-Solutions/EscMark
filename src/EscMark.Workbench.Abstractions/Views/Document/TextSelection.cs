namespace EscMark.Workbench.Abstractions.Views.Document;

/// <summary>
/// An anchored text selection range between two <see cref="TextPosition"/> coordinates, supporting both stream and rectangular box selection.
/// </summary>
/// <param name="Anchor">Position where the selection started.</param>
/// <param name="Active">Current moving end of the selection.</param>
/// <param name="IsBox">Whether this selection is a rectangular column/box selection (Alt+Drag).</param>
public readonly record struct TextSelection(TextPosition Anchor, TextPosition Active, bool IsBox = false)
{
    /// <summary>Whether the selection covers zero characters.</summary>
    public bool IsEmpty => IsBox
        ? Anchor.Column == Active.Column
        : Anchor == Active;

    /// <summary>The earlier boundary of a stream selection (or top-most line for box selection).</summary>
    public TextPosition Start => Anchor <= Active ? Anchor : Active;

    /// <summary>The later boundary of a stream selection (or bottom-most line for box selection).</summary>
    public TextPosition End => Anchor <= Active ? Active : Anchor;

    /// <summary>Minimum zero-based line index covered by this selection.</summary>
    public int MinLine => Math.Min(Anchor.Line, Active.Line);

    /// <summary>Maximum zero-based line index covered by this selection.</summary>
    public int MaxLine => Math.Max(Anchor.Line, Active.Line);

    /// <summary>Minimum zero-based column index for box selections.</summary>
    public int MinColumn => Math.Min(Anchor.Column, Active.Column);

    /// <summary>Maximum zero-based column index for box selections.</summary>
    public int MaxColumn => Math.Max(Anchor.Column, Active.Column);
}
