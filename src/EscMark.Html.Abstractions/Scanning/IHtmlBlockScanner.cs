namespace EscMark.Html.Abstractions.Scanning;

/// <summary>
/// Detects CommonMark HTML block start lines, termination lines, and balanced multiline container depths.
/// </summary>
public interface IHtmlBlockScanner
{
    /// <summary>
    /// Determines whether a leading-whitespace-trimmed line starts an HTML block.
    /// </summary>
    /// <param name="trimmedLine">Line content with leading indentation stripped.</param>
    /// <param name="boundary">Detected termination rule and optional balanced container tag.</param>
    /// <returns><see langword="true"/> when the line begins an HTML block; otherwise <see langword="false"/>.</returns>
    bool TryDetectBlockStart(ReadOnlySpan<char> trimmedLine, out HtmlBlockBoundary boundary);

    /// <summary>
    /// Determines whether <paramref name="line"/> satisfies the termination rule <paramref name="endKind"/>.
    /// </summary>
    /// <param name="line">Line content to inspect.</param>
    /// <param name="endKind">Termination condition returned by <see cref="TryDetectBlockStart"/>.</param>
    /// <returns><see langword="true"/> when the HTML block ends on this line.</returns>
    bool IsBlockEndLine(ReadOnlySpan<char> line, HtmlBlockEndKind endKind);

    /// <summary>
    /// Updates balanced nesting depth for <paramref name="containerTag"/> across all tags appearing on <paramref name="line"/>.
    /// </summary>
    /// <param name="line">Line content to scan.</param>
    /// <param name="containerTag">Opening container tag name being balanced.</param>
    /// <param name="currentDepth">Current open container depth prior to this line.</param>
    /// <returns>Updated open container depth after scanning <paramref name="line"/>.</returns>
    int UpdateContainerDepth(ReadOnlySpan<char> line, ReadOnlySpan<char> containerTag, int currentDepth);
}
