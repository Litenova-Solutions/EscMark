using EscMark.Markdown.Abstractions.Layout.Regions;
using EscMark.Markdown.Abstractions.Parsing.Extensions;

namespace EscMark.Markdown.Abstractions.Parsing;

/// <summary>
/// Width-independent intermediate representation of a parsed Markdown block.
/// Exposed via <see cref="IMarkdownDocument.Blocks"/> and laid out by <see cref="IMarkdownDocument.CreateLayout"/>.
/// </summary>
public abstract class MarkdownBlock
{
    /// <summary>
    /// Zero-based UTF-16 character offset in the raw Markdown source where this block begins.
    /// </summary>
    public required int SourceOffset { get; init; }

    /// <summary>
    /// One-based Markdown source line number where this block begins, or <see langword="null"/> for synthetic blocks.
    /// </summary>
    public int? SourceLine { get; init; }

    /// <summary>
    /// Number of enclosing blockquote nesting levels.
    /// </summary>
    public required int BlockquoteDepth { get; init; }

    /// <summary>
    /// A Markdown heading block with an explicit heading level (1 to 6).
    /// </summary>
    public sealed class Heading : MarkdownBlock
    {
        /// <summary>
        /// Ordered styled spans forming the heading text.
        /// </summary>
        public required ReadOnlyMemory<StyledSpan> Spans { get; init; }

        /// <summary>
        /// Markdown heading level from 1 (largest) to 6 (smallest).
        /// </summary>
        public required byte Level { get; init; }

        /// <summary>
        /// Whether this heading should be horizontally centered within the preview content width.
        /// </summary>
        public bool Centered { get; init; }

        /// <summary>
        /// Horizontal alignment hint for this heading.
        /// </summary>
        public TextAlignment Alignment { get; init; }

        /// <summary>
        /// Metadata entries for inline images embedded inside this heading.
        /// </summary>
        public IReadOnlyList<InlineImageEntry> InlineImages { get; init; } = [];
    }

    /// <summary>
    /// A logical line of styled spans (paragraph, list item, or raw HTML line) that wraps to the viewport width.
    /// </summary>
    public sealed class StyledText : MarkdownBlock
    {
        /// <summary>
        /// Ordered styled spans forming the logical line.
        /// </summary>
        public required ReadOnlyMemory<StyledSpan> Spans { get; init; }

        /// <summary>
        /// Leading list marker width in character columns for hanging continuation indents.
        /// </summary>
        public required int ListMarkerWidth { get; init; }

        /// <summary>
        /// Whether wrapped lines of this block should be horizontally centered within the preview content width.
        /// </summary>
        public bool Centered { get; init; }

        /// <summary>
        /// Horizontal alignment hint for wrapped lines of this block.
        /// </summary>
        public TextAlignment Alignment { get; init; }

        /// <summary>
        /// Metadata entries for inline images embedded inside this block.
        /// </summary>
        public IReadOnlyList<InlineImageEntry> InlineImages { get; init; } = [];

        /// <summary>
        /// Optional task checkbox metadata when this block represents a GFM task list item.
        /// </summary>
        public TaskCheckboxMetadata? TaskCheckbox { get; init; }
    }

    /// <summary>
    /// A pre-highlighted fenced or indented code block rendered inside a box-drawing frame.
    /// </summary>
    public sealed class CodeFence : MarkdownBlock
    {
        /// <summary>
        /// Optional language label extracted from the fence info string.
        /// </summary>
        public required string LanguageLabel { get; init; }

        /// <summary>
        /// Original unformatted source text of the code block.
        /// </summary>
        public required string RawCode { get; init; }

        /// <summary>
        /// Pre-highlighted styled rows grouped by source code line.
        /// </summary>
        public required ReadOnlyMemory<StyledTextRow> Lines { get; init; }
    }

    /// <summary>
    /// A full-width horizontal divider line.
    /// </summary>
    public sealed class HorizontalRule : MarkdownBlock
    {
    }

    /// <summary>
    /// A vertical blank separator line that preserves enclosing blockquote bars.
    /// </summary>
    public sealed class BlankLine : MarkdownBlock
    {
    }

    /// <summary>
    /// A GFM table with pre-styled header and body rows rendered with box-drawing borders.
    /// </summary>
    public sealed class Table : MarkdownBlock
    {
        /// <summary>
        /// Ordered rows containing pre-styled table cells.
        /// </summary>
        public required IReadOnlyList<TableRow> Rows { get; init; }

        /// <summary>
        /// Column alignments extracted from the table delimiter row.
        /// </summary>
        public required IReadOnlyList<TableAlignment> Alignments { get; init; }
    }

    /// <summary>
    /// A standalone Markdown image or linked image block.
    /// </summary>
    public sealed class Image : MarkdownBlock
    {
        /// <summary>
        /// Raw image URL or relative file path from the Markdown source.
        /// </summary>
        public required string Source { get; init; }

        /// <summary>
        /// Alternative text describing the image, or empty when omitted.
        /// </summary>
        public required string AltText { get; init; }

        /// <summary>
        /// Hyperlink destination when the image is wrapped in a link, or <see langword="null"/> otherwise.
        /// </summary>
        public string? LinkTarget { get; init; }

        /// <summary>
        /// Optional dark-theme image source extracted from an HTML <c>&lt;picture&gt;</c> <c>prefers-color-scheme: dark</c> source.
        /// </summary>
        public string? DarkSource { get; init; }

        /// <summary>
        /// Optional light-theme image source extracted from an HTML <c>&lt;picture&gt;</c> <c>prefers-color-scheme: light</c> source.
        /// </summary>
        public string? LightSource { get; init; }

        /// <summary>
        /// Optional explicit display width hint in logical pixels (from HTML <c>width</c> attribute).
        /// </summary>
        public int? PreferredWidthPx { get; init; }

        /// <summary>
        /// Optional explicit display height hint in logical pixels (from HTML <c>height</c> attribute).
        /// </summary>
        public int? PreferredHeightPx { get; init; }

        /// <summary>
        /// Optional percentage width relative to the containing content width.
        /// </summary>
        public int? WidthPercent { get; init; }

        /// <summary>
        /// Theme visibility constraint derived from URL fragment suffixes such as <c>#gh-dark-mode-only</c>.
        /// </summary>
        public ImageThemeVisibility ThemeVisibility { get; init; }

        /// <summary>
        /// Whether the image should be horizontally centered within the preview content width.
        /// </summary>
        public bool Centered { get; init; }

        /// <summary>
        /// Horizontal alignment hint for this image block.
        /// </summary>
        public TextAlignment Alignment { get; init; }
    }

    /// <summary>
    /// A horizontal flowing row of inline images or linked badges (such as shields.io status badges).
    /// </summary>
    public sealed class ImageStrip : MarkdownBlock
    {
        /// <summary>Ordered inline image or badge items arranged horizontally.</summary>
        public required IReadOnlyList<ImageStripItem> Items { get; init; }

        /// <summary>Whether wrapped rows of this strip should be horizontally centered.</summary>
        public bool Centered { get; init; }
    }

    /// <summary>
    /// A diagram or display math block rendered graphically with pre-highlighted fallback rows.
    /// </summary>
    public sealed class Diagram : MarkdownBlock
    {
        /// <summary>Gets the diagram renderer kind (Mermaid or display math).</summary>
        public required DiagramBlockKind Kind { get; init; }

        /// <summary>Gets the language label from the fence or <c>math</c>.</summary>
        public required string LanguageLabel { get; init; }

        /// <summary>Gets the raw unformatted source text of the diagram or formula.</summary>
        public required string RawSource { get; init; }

        /// <summary>Gets the pre-highlighted fallback rows displayed when no graphical renderer is active.</summary>
        public required ReadOnlyMemory<StyledTextRow> FallbackLines { get; init; }
    }

    /// <summary>
    /// Marks the opening and summary line of a collapsible HTML <c>&lt;details&gt;</c> section.
    /// </summary>
    public sealed class DetailsStart : MarkdownBlock
    {
        /// <summary>Gets the typed identifier matching the corresponding <see cref="DetailsEnd"/> block.</summary>
        public required DetailsSectionId Id { get; init; }

        /// <summary>Gets the styled spans forming the summary header text.</summary>
        public required ReadOnlyMemory<StyledSpan> SummarySpans { get; init; }

        /// <summary>Gets whether the <c>open</c> attribute was set on the <c>&lt;details&gt;</c> tag.</summary>
        public required bool IsInitiallyOpen { get; init; }

        /// <summary>Gets the horizontal alignment hint for the summary line.</summary>
        public TextAlignment Alignment { get; init; }

        /// <summary>Gets metadata entries for inline images embedded inside the summary line.</summary>
        public IReadOnlyList<InlineImageEntry> InlineImages { get; init; } = [];
    }

    /// <summary>
    /// Marks the closing boundary of a collapsible HTML <c>&lt;details&gt;</c> section.
    /// </summary>
    public sealed class DetailsEnd : MarkdownBlock
    {
        /// <summary>Gets the typed identifier matching the corresponding <see cref="DetailsStart"/> block.</summary>
        public required DetailsSectionId Id { get; init; }
    }

    /// <summary>
    /// Marks the opening boundary of a GitHub-style blockquote alert (<c>[!NOTE]</c>, <c>[!TIP]</c>, etc.).
    /// </summary>
    public sealed class CalloutStart : MarkdownBlock
    {
        /// <summary>Gets the semantic alert category.</summary>
        public required AlertKind Kind { get; init; }
    }

    /// <summary>
    /// Marks the closing boundary of a GitHub-style blockquote alert.
    /// </summary>
    public sealed class CalloutEnd : MarkdownBlock
    {
        /// <summary>Gets the semantic alert category.</summary>
        public required AlertKind Kind { get; init; }
    }
}
