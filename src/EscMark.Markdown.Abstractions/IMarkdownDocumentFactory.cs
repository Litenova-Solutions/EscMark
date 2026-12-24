namespace EscMark.Markdown.Abstractions;

/// <summary>
/// Creates <see cref="IMarkdownDocument"/> aggregate roots from raw Markdown text or logical lines.
/// </summary>
public interface IMarkdownDocumentFactory
{
    /// <summary>
    /// Creates a document backed by the specified raw Markdown source string.
    /// </summary>
    /// <param name="markdown">Raw Markdown source text.</param>
    /// <returns>A lazy <see cref="IMarkdownDocument"/> over <paramref name="markdown"/>.</returns>
    IMarkdownDocument Create(string markdown);

    /// <summary>
    /// Creates a document backed by the specified logical Markdown lines.
    /// </summary>
    /// <param name="lines">Logical lines of the Markdown document without trailing line breaks.</param>
    /// <returns>A lazy <see cref="IMarkdownDocument"/> over <paramref name="lines"/>.</returns>
    IMarkdownDocument Create(IReadOnlyList<string> lines);
}
