namespace EscMark.Html.Abstractions.Scanning;

/// <summary>
/// Scans inline HTML comments, void tags, paired formatting tags, and fallback raw tags inside prose spans.
/// </summary>
public interface IHtmlInlineScanner
{
    /// <summary>
    /// Attempts to scan an inline HTML construct starting at <paramref name="position"/> (which must point to <c>&lt;</c>).
    /// </summary>
    /// <param name="buffer">Input buffer containing the inline span.</param>
    /// <param name="position">Starting character index within <paramref name="buffer"/>.</param>
    /// <param name="match">Details of the matched construct when successful.</param>
    /// <returns><see langword="true"/> when a valid inline HTML construct was matched; otherwise <see langword="false"/>.</returns>
    bool TryScanInline(ReadOnlySpan<char> buffer, int position, out HtmlInlineMatch match);
}
