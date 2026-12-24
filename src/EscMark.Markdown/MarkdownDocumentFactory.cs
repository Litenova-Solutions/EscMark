using EscMark.Markdown.Abstractions;
using EscMark.Markdown.Layout;
using EscMark.Markdown.Parsing;
using EscMark.Markdown.Syntax;
using EscMark.Markdown.Tables;

namespace EscMark.Markdown;

/// <summary>
/// Default entry point creating <see cref="IMarkdownDocument"/> instances wired with EscMark's parsing, layout, highlighting, and table formatting engines.
/// </summary>
public sealed class MarkdownDocumentFactory : IMarkdownDocumentFactory
{
    private readonly MarkdownParser _parser;
    private readonly LayoutComposer _layoutComposer;
    private readonly EditorMarkdownHighlighter _editorHighlighter;
    private readonly MarkdownTableFormatter _tableFormatter;

    /// <summary>
    /// Initializes a new <see cref="MarkdownDocumentFactory"/> with all default internal services.
    /// </summary>
    public MarkdownDocumentFactory()
    {
        SyntaxHighlighter syntax = new();
        _tableFormatter = new MarkdownTableFormatter();
        _editorHighlighter = new EditorMarkdownHighlighter(syntax);
        _parser = new MarkdownParser(syntax);
        _layoutComposer = new LayoutComposer();
    }

    /// <summary>
    /// Creates a default <see cref="MarkdownDocumentFactory"/> instance.
    /// </summary>
    /// <returns>A ready-to-use <see cref="MarkdownDocumentFactory"/>.</returns>
    public static MarkdownDocumentFactory CreateDefault() => new();

    /// <inheritdoc />
    public IMarkdownDocument Create(string markdown)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        return new MarkdownDocument(markdown, _parser, _layoutComposer, _editorHighlighter, _tableFormatter);
    }

    /// <inheritdoc />
    public IMarkdownDocument Create(IReadOnlyList<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        return new MarkdownDocument(lines, _parser, _layoutComposer, _editorHighlighter, _tableFormatter);
    }
}
