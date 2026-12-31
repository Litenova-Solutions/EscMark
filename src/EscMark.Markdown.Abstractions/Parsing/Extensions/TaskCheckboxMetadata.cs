namespace EscMark.Markdown.Abstractions.Parsing.Extensions;

/// <summary>
/// Source coordinates for an interactive GFM task list checkbox (<c>[ ]</c> or <c>[x]</c>).
/// </summary>
public sealed class TaskCheckboxMetadata
{
    /// <summary>Gets the one-based source line number containing the task checkbox.</summary>
    public required int SourceLine { get; init; }

    /// <summary>Gets the zero-based UTF-16 character offset within the source line of the checkbox state character (<c>' '</c>, <c>'x'</c>, or <c>'X'</c>).</summary>
    public required int BracketContentOffset { get; init; }

    /// <summary>Gets whether the checkbox is currently checked.</summary>
    public required bool IsChecked { get; init; }

    /// <summary>Gets the zero-based character column within the rendered list item line where the checkbox begins.</summary>
    public required int MarkerStartColumn { get; init; }
}
