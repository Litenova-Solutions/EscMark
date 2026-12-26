using EscMark.Html.Abstractions;
using EscMark.Html.Abstractions.Nodes;
using EscMark.Html.Abstractions.Scanning;

namespace EscMark.Html.Parsing;

/// <summary>
/// Default <see cref="IHtmlParser"/> combining entity decoding, block/inline scanning, and fragment tree construction.
/// </summary>
internal sealed class HtmlParser : IHtmlParser
{
    private readonly HtmlTreeBuilder _treeBuilder;

    public HtmlParser(
        IHtmlEntityDecoder entities,
        IHtmlBlockScanner blockScanner,
        IHtmlInlineScanner inlineScanner,
        HtmlTreeBuilder treeBuilder)
    {
        ArgumentNullException.ThrowIfNull(entities);
        ArgumentNullException.ThrowIfNull(blockScanner);
        ArgumentNullException.ThrowIfNull(inlineScanner);
        ArgumentNullException.ThrowIfNull(treeBuilder);

        Entities = entities;
        BlockScanner = blockScanner;
        InlineScanner = inlineScanner;
        _treeBuilder = treeBuilder;
    }

    public IHtmlEntityDecoder Entities { get; }

    public IHtmlBlockScanner BlockScanner { get; }

    public IHtmlInlineScanner InlineScanner { get; }

    public HtmlFragment ParseFragment(ReadOnlyMemory<char> html, HtmlParseOptions? options = null)
        => _treeBuilder.Build(html, options ?? HtmlParseOptions.Default);

    public HtmlFragment ParseFragment(string html, HtmlParseOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(html);
        return _treeBuilder.Build(html.AsMemory(), options ?? HtmlParseOptions.Default);
    }
}
