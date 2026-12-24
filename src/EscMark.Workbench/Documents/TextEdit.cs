using EscMark.Workbench.Abstractions.Views.Document;

namespace EscMark.Workbench.Documents;

/// <summary>
/// Reversible edit descriptor stored on the <see cref="UndoHistory"/> stacks.
/// </summary>
internal sealed class TextEdit
{
    /// <summary>Starting logical buffer position of the edit.</summary>
    public required TextPosition Start { get; init; }

    /// <summary>Text removed by the forward edit.</summary>
    public required string RemovedText { get; init; }

    /// <summary>Text inserted by the forward edit.</summary>
    public required string InsertedText { get; init; }

    /// <summary>Caret position prior to the forward edit.</summary>
    public required TextPosition CursorBefore { get; init; }

    /// <summary>Caret position following the forward edit.</summary>
    public required TextPosition CursorAfter { get; init; }
}
