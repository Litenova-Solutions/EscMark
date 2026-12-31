namespace EscMark.Markdown.Abstractions.Layout.Regions;

/// <summary>
/// Describes a heading entry in a document outline with its visual line position and anchor slug.
/// </summary>
public sealed class DocumentHeading
{
    /// <summary>Gets the Markdown heading level from 1 to 6.</summary>
    public required byte Level { get; init; }

    /// <summary>Gets the plain-text title of the heading.</summary>
    public required string Title { get; init; }

    /// <summary>Gets the zero-based visual line index where the heading appears in the layout.</summary>
    public required int VisualLineIndex { get; init; }

    /// <summary>Gets the one-based Markdown source line number where the heading originates, or <see langword="null"/>.</summary>
    public int? SourceLineNumber { get; init; }

    /// <summary>Gets the GitHub-style anchor slug derived from the heading title.</summary>
    public required string AnchorSlug { get; init; }
}
