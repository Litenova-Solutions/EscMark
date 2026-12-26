using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Workspace;

namespace EscMark.Workbench.Navigation;

/// <summary>
/// Immutable snapshot of a document location and pane scroll state recorded in <see cref="NavigationHistory"/>.
/// </summary>
/// <param name="FileId">Identifier of the active workspace file.</param>
/// <param name="PreviewScrollPx">Vertical preview scroll offset in physical pixels.</param>
/// <param name="EditorScrollPx">Vertical editor scroll offset in physical pixels.</param>
/// <param name="CursorPosition">Active editor caret position.</param>
internal readonly record struct NavigationLocation(
    FileEntryId FileId,
    float PreviewScrollPx,
    float EditorScrollPx,
    TextPosition CursorPosition)
{
    /// <summary>Returns whether this location points to the same file, caret, and scroll offset as <paramref name="other"/>.</summary>
    public bool IsSamePositionAs(NavigationLocation other)
        => FileId == other.FileId
            && CursorPosition == other.CursorPosition
            && MathF.Abs(PreviewScrollPx - other.PreviewScrollPx) < 1.0f
            && MathF.Abs(EditorScrollPx - other.EditorScrollPx) < 1.0f;
}
