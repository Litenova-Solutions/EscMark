using EscMark.Workbench.Abstractions.Views.Document;

namespace EscMark.Workbench.Documents;

/// <summary>
/// Detects and normalizes line-ending sequences for <see cref="TextBuffer"/>.
/// </summary>
internal sealed class LineEndingNormalizer
{
    /// <summary>
    /// Detects the line-ending style present in <paramref name="content"/>.
    /// </summary>
    /// <param name="content">Raw text content to inspect.</param>
    /// <returns><see cref="LineEnding.CarriageReturnLineFeed"/> if CRLF is detected; otherwise <see cref="LineEnding.LineFeed"/>.</returns>
    public LineEnding Detect(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return content.Contains("\r\n", StringComparison.Ordinal)
            ? LineEnding.CarriageReturnLineFeed
            : LineEnding.LineFeed;
    }

    /// <summary>
    /// Normalizes CRLF and lone CR line endings to LF without allocating when no CR is present.
    /// </summary>
    /// <param name="text">Input text to normalize.</param>
    /// <returns>Text using only LF (<c>\n</c>) line endings.</returns>
    public string NormalizeToLf(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.AsSpan().IndexOf('\r') >= 0
            ? text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n')
            : text;
    }
}
