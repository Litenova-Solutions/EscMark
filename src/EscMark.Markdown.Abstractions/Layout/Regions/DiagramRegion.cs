using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Parsing.Extensions;

namespace EscMark.Markdown.Abstractions.Layout.Regions;

/// <summary>
/// Locates a rendered diagram or display math region inside a <see cref="DocumentLayout"/>.
/// </summary>
public sealed class DiagramRegion
{
    /// <summary>Gets the typed zero-based identifier of this diagram region.</summary>
    public required DiagramId Id { get; init; }

    /// <summary>Gets the kind of diagram content (Mermaid or display math).</summary>
    public required DiagramBlockKind Kind { get; init; }

    /// <summary>Gets the fence language label (for example <c>mermaid</c> or <c>math</c>).</summary>
    public required string LanguageLabel { get; init; }

    /// <summary>Gets the raw unformatted source text of the diagram or formula.</summary>
    public required string RawSource { get; init; }

    /// <summary>Gets the zero-based visual line index of the anchor line emitted for this diagram.</summary>
    public required int VisualLineIndex { get; init; }

    /// <summary>Gets the one-based Markdown source line number where this diagram begins, or <see langword="null"/> for synthetic blocks.</summary>
    public int? SourceLineNumber { get; init; }

    /// <summary>Gets the leading blockquote indentation width in character columns.</summary>
    public required int BlockquoteColumns { get; init; }

    /// <summary>Gets the zero-based UTF-16 character offset in the Markdown source where this diagram begins.</summary>
    public required int SourceOffset { get; init; }

    /// <summary>Gets the pre-highlighted fallback rows displayed when no diagram renderer is available.</summary>
    public required ReadOnlyMemory<StyledTextRow> FallbackLines { get; init; }
}
