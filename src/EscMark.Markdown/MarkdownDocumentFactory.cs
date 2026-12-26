using EscMark.Html.Abstractions;
using EscMark.Markdown.Abstractions;
using EscMark.Markdown.Layout;
using EscMark.Markdown.Parsing;
using EscMark.Markdown.Syntax;
using EscMark.Markdown.Tables;

namespace EscMark.Markdown;

/// <summary>
/// Default entry point creating <see cref="IMarkdownDocument"/> instances wired with EscMark's parsing, layout, highlighting, and table formatting services.
/// </summary>
public sealed class MarkdownDocumentFactory : IMarkdownDocumentFactory
{
    private readonly MarkdownParser _parser;
    private readonly LayoutComposer _layoutComposer;
    private readonly EditorMarkdownHighlighter _editorHighlighter;
    private readonly MarkdownTableFormatter _tableFormatter;

    /// <summary>
    /// Initializes a new <see cref="MarkdownDocumentFactory"/> with the supplied HTML parser and default internal Markdown services.
    /// </summary>
    /// <param name="htmlParser">HTML fragment parser, scanner, and entity decoder used for embedded HTML in Markdown.</param>
    public MarkdownDocumentFactory(IHtmlParser htmlParser)
    {
        ArgumentNullException.ThrowIfNull(htmlParser);
        SyntaxHighlighter syntax = new();
        _tableFormatter = new MarkdownTableFormatter();
        _editorHighlighter = new EditorMarkdownHighlighter(syntax);
        _parser = new MarkdownParser(syntax, htmlParser);
        _layoutComposer = new LayoutComposer();
    }

    /// <summary>
    /// Creates a default <see cref="MarkdownDocumentFactory"/> instance wired with <paramref name="htmlParser"/>.
    /// </summary>
    /// <param name="htmlParser">HTML fragment parser, scanner, and entity decoder used for embedded HTML in Markdown.</param>
    /// <returns>A ready-to-use <see cref="MarkdownDocumentFactory"/>.</returns>
    public static MarkdownDocumentFactory CreateDefault(IHtmlParser htmlParser) => new(htmlParser);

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
