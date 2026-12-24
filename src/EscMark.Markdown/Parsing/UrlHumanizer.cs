namespace EscMark.Markdown.Parsing;

/// <summary>
/// Converts raw URLs into concise human-readable display labels by stripping common prefixes and trailing slashes.
/// </summary>
internal static class UrlHumanizer
{
    private const string HttpsPrefix = "https://";
    private const string HttpPrefix = "http://";
    private const string WwwPrefix = "www.";

    internal static string Humanize(string url)
    {
        ReadOnlySpan<char> span = url.AsSpan();
        span = TrimPrefix(span, HttpsPrefix);
        if (span.Length == url.Length)
        {
            span = TrimPrefix(span, HttpPrefix);
        }

        span = TrimPrefix(span, WwwPrefix);
        return span.TrimEnd('/').ToString();
    }

    private static ReadOnlySpan<char> TrimPrefix(ReadOnlySpan<char> span, string prefix)
        => span.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? span[prefix.Length..]
            : span;
}
