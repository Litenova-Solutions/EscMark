using EscMark.Markdown.Abstractions.Parsing.Extensions;

namespace EscMark.Markdown.Abstractions.Layout.Regions;

/// <summary>
/// Locates a GitHub-style blockquote alert region inside a <see cref="DocumentLayout"/>.
/// </summary>
public sealed class CalloutRegion
{
    /// <summary>Gets the semantic alert category.</summary>
    public required AlertKind Kind { get; init; }

    /// <summary>Gets the zero-based visual line index where the callout begins.</summary>
    public required int StartVisualLine { get; init; }

    /// <summary>Gets the exclusive zero-based visual line index where the callout ends.</summary>
    public required int EndVisualLineExclusive { get; init; }

    /// <summary>Gets the zero-based visual line index of the callout title line.</summary>
    public required int TitleLineIndex { get; init; }

    /// <summary>Gets the leading blockquote indentation width in character columns.</summary>
    public required int BlockquoteColumns { get; init; }
}
