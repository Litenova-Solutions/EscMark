using EscMark.Markdown.Abstractions.Parsing;

namespace EscMark.Markdown.Parsing;

/// <summary>
/// Width-independent result of parsing Markdown source text into blocks and deduplicated links.
/// </summary>
internal sealed class ParsedMarkdown
{
    public static ParsedMarkdown Empty { get; } = new()
    {
        Blocks = [],
        Links = [],
    };

    public required IReadOnlyList<MarkdownBlock> Blocks { get; init; }

    public required IReadOnlyList<DocumentLink> Links { get; init; }
}
