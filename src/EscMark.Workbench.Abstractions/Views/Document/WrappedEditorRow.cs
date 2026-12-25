using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Tables;

namespace EscMark.Workbench.Abstractions.Views.Document;

/// <summary>
/// A single visual row in the raw markdown editor after optional soft wrapping, stored compactly as a value type.
/// </summary>
public readonly struct WrappedEditorRow
{
    /// <summary>Zero-based logical line index inside the source text buffer.</summary>
    public required int LogicalLine { get; init; }

    /// <summary>Zero-based character offset inside the logical line.</summary>
    public required int StartColumn { get; init; }

    /// <summary>Number of characters painted on this visual row.</summary>
    public required int Length { get; init; }

    /// <summary>Whether this row begins the logical line and should show the line number.</summary>
    public required bool IsFirstRowOfLine { get; init; }

    /// <summary>Syntax-highlighted spans sliced to this visual row.</summary>
    public required ReadOnlyMemory<StyledSpan> Spans { get; init; }

    /// <summary>Identifier of the scrollable editor table block this row belongs to, or <see langword="null"/> for normal lines.</summary>
    public EditorTableId? TableId { get; init; }

    /// <summary>Whether this row is the dedicated 1-row horizontal scrollbar footer beneath a wide scrollable table block.</summary>
    public bool IsTableScrollbarRow { get; init; }
}
