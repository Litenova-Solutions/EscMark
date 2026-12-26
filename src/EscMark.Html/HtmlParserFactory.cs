using EscMark.Html.Abstractions;
using EscMark.Html.Entities;
using EscMark.Html.Lexing;
using EscMark.Html.Parsing;

namespace EscMark.Html;

/// <summary>
/// Public entry point creating <see cref="IHtmlParser"/> instances wired with EscMark's entity decoder, tag lexer, and fragment parser.
/// </summary>
public sealed class HtmlParserFactory
{
    private HtmlParserFactory()
    {
    }

    /// <summary>
    /// Creates a default <see cref="IHtmlParser"/> instance.
    /// </summary>
    /// <returns>A ready-to-use <see cref="IHtmlParser"/>.</returns>
    public static IHtmlParser CreateDefault()
    {
        var entities = new HtmlEntityDecoder(new HtmlNamedEntityTable());
        var registry = new HtmlTagRegistry();
        var lexer = new HtmlTagLexer(registry);
        var attributes = new HtmlAttributeReader(entities);
        var treeBuilder = new HtmlTreeBuilder(lexer, attributes, registry);
        var blockScanner = new HtmlBlockScanner(lexer, registry);
        var inlineScanner = new HtmlInlineScanner(lexer, attributes, registry);
        return new HtmlParser(entities, blockScanner, inlineScanner, treeBuilder);
    }
}
