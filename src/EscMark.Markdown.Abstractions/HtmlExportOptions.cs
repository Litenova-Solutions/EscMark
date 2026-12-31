using EscMark.Markdown.Abstractions.Parsing.Extensions;

namespace EscMark.Markdown.Abstractions;

/// <summary>
/// Configuration for exporting a Markdown document as a standalone HTML5 file via <see cref="IMarkdownDocument.ExportHtml"/>.
/// </summary>
public sealed class HtmlExportOptions
{
    /// <summary>Gets the HTML document title placed in the <c>&lt;title&gt;</c> element.</summary>
    public string? Title { get; init; }

    /// <summary>Gets whether the exported stylesheet defaults to dark theme colors.</summary>
    public bool IsDarkTheme { get; init; }

    /// <summary>
    /// Gets an optional callback that converts a <see cref="DiagramBlockKind"/> and its raw source into an inline SVG string.
    /// Returning <see langword="null"/> or an empty string falls back to a formatted <c>&lt;pre&gt;&lt;code&gt;</c> block.
    /// </summary>
    public Func<DiagramBlockKind, string, string?>? RenderDiagramSvg { get; init; }
}
