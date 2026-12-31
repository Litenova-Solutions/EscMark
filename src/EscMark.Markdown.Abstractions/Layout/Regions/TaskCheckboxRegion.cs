namespace EscMark.Markdown.Abstractions.Layout.Regions;

/// <summary>
/// Locates an interactive GFM task list checkbox inside a <see cref="DocumentLayout"/>.
/// </summary>
public sealed class TaskCheckboxRegion
{
    /// <summary>Gets the zero-based visual line index containing the task checkbox.</summary>
    public required int VisualLineIndex { get; init; }

    /// <summary>Gets the inclusive zero-based character column where the checkbox begins.</summary>
    public required int StartColumn { get; init; }

    /// <summary>Gets the exclusive zero-based character column where the checkbox ends.</summary>
    public required int EndColumnExclusive { get; init; }

    /// <summary>Gets the one-based source line number containing the task checkbox.</summary>
    public required int SourceLine { get; init; }

    /// <summary>Gets the zero-based UTF-16 character offset within the source line of the checkbox state character.</summary>
    public required int BracketContentOffset { get; init; }

    /// <summary>Gets whether the checkbox is currently checked.</summary>
    public required bool IsChecked { get; init; }
}
