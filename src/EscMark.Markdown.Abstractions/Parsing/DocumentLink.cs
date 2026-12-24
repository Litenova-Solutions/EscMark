namespace EscMark.Markdown.Abstractions.Parsing;

/// <summary>
/// A deduplicated hyperlink discovered in a parsed Markdown document.
/// </summary>
public sealed class DocumentLink
{
    /// <summary>
    /// Human-readable label associated with the hyperlink.
    /// </summary>
    public required string DisplayText { get; init; }

    /// <summary>
    /// Destination URL or relative file path.
    /// </summary>
    public required string Url { get; init; }
}
