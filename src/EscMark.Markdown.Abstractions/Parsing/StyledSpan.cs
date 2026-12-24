using EscMark.Markdown.Abstractions.Styling;

namespace EscMark.Markdown.Abstractions.Parsing;

/// <summary>
/// A contiguous run of text sharing a semantic <see cref="TextStyle"/>, optional hyperlink target, and optional UTF-16 source range.
/// </summary>
/// <param name="Text">The text content of the span.</param>
/// <param name="Style">The semantic color and decoration style.</param>
/// <param name="LinkTarget">The target URL or relative path if this span belongs to a hyperlink.</param>
/// <param name="Source">Exact UTF-16 range in the raw Markdown source, or <see langword="null"/> for synthetic spans.</param>
public readonly record struct StyledSpan(
    string Text,
    TextStyle Style,
    string? LinkTarget = null,
    SourceRange? Source = null);
