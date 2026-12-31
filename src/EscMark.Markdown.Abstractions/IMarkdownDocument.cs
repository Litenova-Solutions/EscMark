using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Syntax;
using EscMark.Markdown.Abstractions.Tables;

namespace EscMark.Markdown.Abstractions;

/// <summary>
/// Represents a Markdown document aggregate exposing lazily parsed structure, layout, syntax highlighting, table formatting, and HTML export.
/// </summary>
public interface IMarkdownDocument
{
    /// <summary>
    /// Gets the raw Markdown source text for this document.
    /// </summary>
    string SourceText { get; }

    /// <summary>
    /// Gets the logical lines of this Markdown document.
    /// </summary>
    IReadOnlyList<string> SourceLines { get; }

    /// <summary>
    /// Gets the parsed width-independent Markdown blocks for this document.
    /// </summary>
    IReadOnlyList<MarkdownBlock> Blocks { get; }

    /// <summary>
    /// Gets the deduplicated hyperlinks extracted from this document.
    /// </summary>
    IReadOnlyList<DocumentLink> Links { get; }

    /// <summary>
    /// Gets the GitHub Flavored Markdown pipe table regions detected in this document.
    /// </summary>
    IReadOnlyList<EditorTableRegion> Tables { get; }

    /// <summary>
    /// Produces a wrapped visual layout for this document using the specified <paramref name="options"/>.
    /// </summary>
    /// <param name="options">Layout configuration including target column width and heading scaling.</param>
    /// <returns>The wrapped <see cref="DocumentLayout"/> for the requested options.</returns>
    DocumentLayout CreateLayout(DocumentLayoutOptions options);

    /// <summary>
    /// Highlights all raw Markdown source lines, including inline formatting, pipe tables, and fenced code blocks.
    /// </summary>
    /// <returns>A <see cref="DocumentHighlight"/> containing styled rows for every logical line.</returns>
    DocumentHighlight Highlight();

    /// <summary>
    /// Formats all GitHub Flavored Markdown pipe tables found in this document.
    /// </summary>
    /// <returns>A <see cref="TableFormatResult"/> describing the modified tables and resulting document lines.</returns>
    TableFormatResult FormatTables();

    /// <summary>
    /// Formats the single GitHub Flavored Markdown pipe table identified by <paramref name="tableId"/>.
    /// </summary>
    /// <param name="tableId">Typed table identifier from <see cref="Tables"/>.</param>
    /// <returns>A <see cref="TableFormatResult"/> describing whether the table changed and its formatted lines.</returns>
    TableFormatResult FormatTable(EditorTableId tableId);

    /// <summary>
    /// Produces an updated document snapshot after editing logical lines [<paramref name="startLine"/> .. <paramref name="startLine"/> + <paramref name="oldLineCount"/>),
    /// incrementally updating cached syntax highlights and table regions without re-scanning unaffected lines.
    /// </summary>
    /// <param name="updatedLines">The full updated line list reflecting the edit.</param>
    /// <param name="startLine">Zero-based first affected line index.</param>
    /// <param name="oldLineCount">Number of lines replaced in the previous snapshot.</param>
    /// <param name="newLineCount">Number of lines present in the replacement range.</param>
    /// <param name="mayAffectTables">Whether the removed or inserted text may alter pipe table or fence boundaries.</param>
    /// <returns>An updated <see cref="IMarkdownDocument"/> sharing unchanged highlight rows.</returns>
    IMarkdownDocument WithLineEdit(
        IReadOnlyList<string> updatedLines,
        int startLine,
        int oldLineCount,
        int newLineCount,
        bool mayAffectTables = true);

    /// <summary>
    /// Exports this document to a standalone, self-contained HTML5 string.
    /// </summary>
    /// <param name="options">Optional export settings including title, theme, and diagram SVG callback.</param>
    /// <returns>The rendered HTML5 document text.</returns>
    string ExportHtml(HtmlExportOptions? options = null);
}
