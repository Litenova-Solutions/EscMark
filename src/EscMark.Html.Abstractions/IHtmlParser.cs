using EscMark.Html.Abstractions.Nodes;
using EscMark.Html.Abstractions.Scanning;

namespace EscMark.Html.Abstractions;

/// <summary>
/// Root entry point for parsing HTML fragments, decoding HTML character references, and scanning HTML block and inline boundaries.
/// </summary>
public interface IHtmlParser
{
    /// <summary>
    /// Gets the HTML character reference decoder for named and numeric entities.
    /// </summary>
    IHtmlEntityDecoder Entities { get; }

    /// <summary>
    /// Gets the HTML block boundary detector and multiline container depth tracker.
    /// </summary>
    IHtmlBlockScanner BlockScanner { get; }

    /// <summary>
    /// Gets the inline HTML tag and comment scanner for embedded markup inside prose.
    /// </summary>
    IHtmlInlineScanner InlineScanner { get; }

    /// <summary>
    /// Parses an HTML fragment slice into an immutable <see cref="HtmlFragment"/> node tree with source offsets.
    /// </summary>
    /// <param name="html">Source HTML character memory slice.</param>
    /// <param name="options">Optional parsing options; defaults to <see cref="HtmlParseOptions.Default"/>.</param>
    /// <returns>The parsed <see cref="HtmlFragment"/>.</returns>
    HtmlFragment ParseFragment(ReadOnlyMemory<char> html, HtmlParseOptions? options = null);

    /// <summary>
    /// Parses an HTML fragment string into an immutable <see cref="HtmlFragment"/> node tree with source offsets.
    /// </summary>
    /// <param name="html">Source HTML text.</param>
    /// <param name="options">Optional parsing options; defaults to <see cref="HtmlParseOptions.Default"/>.</param>
    /// <returns>The parsed <see cref="HtmlFragment"/>.</returns>
    HtmlFragment ParseFragment(string html, HtmlParseOptions? options = null);
}
