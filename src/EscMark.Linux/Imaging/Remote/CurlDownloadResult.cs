namespace EscMark.Linux.Imaging.Remote;

/// <summary>
/// Structured outcome of a native <c>libcurl</c> HTTP/HTTPS download attempt.
/// </summary>
internal sealed class CurlDownloadResult
{
    /// <summary>Downloaded response body bytes when successful; otherwise <see langword="null"/>.</summary>
    public byte[]? Bytes { get; init; }

    /// <summary>libcurl <c>CURLcode</c> returned by <c>curl_easy_perform</c> (0 indicates success).</summary>
    public int CurlErrorCode { get; init; }

    /// <summary>HTTP response status code reported by libcurl when available; otherwise 0.</summary>
    public long HttpStatusCode { get; init; }

    /// <summary>Short human-readable failure reason when the download did not succeed; otherwise <see langword="null"/>.</summary>
    public string? ErrorDetail { get; init; }

    /// <summary>Whether the transfer completed successfully with a non-empty response body.</summary>
    public bool IsSuccess => Bytes is { Length: > 0 } && CurlErrorCode == 0;
}
