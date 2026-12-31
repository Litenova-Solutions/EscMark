using System.Text;

namespace EscMark.Linux.Imaging.Remote;

/// <summary>
/// Decodes base64 and percent-encoded <c>data:image/...</c> URIs into bounded raw image byte arrays.
/// </summary>
internal sealed class DataUriImageDecoder
{
    /// <summary>Returns <see langword="true"/> when <paramref name="uri"/> begins with the <c>data:image/</c> prefix.</summary>
    public static bool IsDataImageUri(string uri)
        => uri.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase);

    /// <summary>Attempts to decode a <c>data:image/...</c> URI payload up to <paramref name="maxBytes"/>.</summary>
    /// <param name="uri">Full trimmed data URI string.</param>
    /// <param name="maxBytes">Maximum allowed decoded byte length.</param>
    /// <param name="bytes">Decoded image bytes on success; otherwise <see langword="null"/>.</param>
    /// <param name="failureReason">Short human-readable failure reason on error; otherwise <see langword="null"/>.</param>
    public static bool TryDecode(string uri, int maxBytes, out byte[]? bytes, out string? failureReason)
    {
        bytes = null;
        failureReason = null;

        if (!IsDataImageUri(uri) || maxBytes <= 0)
        {
            failureReason = "Invalid data URI";
            return false;
        }

        int commaIndex = uri.IndexOf(',');
        if (commaIndex < 0 || commaIndex + 1 >= uri.Length)
        {
            failureReason = "Malformed data URI";
            return false;
        }

        ReadOnlySpan<char> header = uri.AsSpan(5, commaIndex - 5);
        bool isBase64 = header.EndsWith(";base64", StringComparison.OrdinalIgnoreCase);
        ReadOnlySpan<char> payload = uri.AsSpan(commaIndex + 1);

        if (isBase64)
        {
            return TryDecodeBase64(payload, maxBytes, out bytes, out failureReason);
        }

        return TryDecodePercentEncoded(payload, maxBytes, out bytes, out failureReason);
    }

    private static bool TryDecodeBase64(ReadOnlySpan<char> payload, int maxBytes, out byte[]? bytes, out string? failureReason)
    {
        bytes = null;
        failureReason = null;

        // Rough upper bound check before allocating.
        long estimatedBytes = ((long)payload.Length * 3) / 4;
        if (estimatedBytes > (long)maxBytes + 4)
        {
            failureReason = "Data URI exceeds size limit";
            return false;
        }

        string cleaned = payload.ToString();
        try
        {
            byte[] decoded = Convert.FromBase64String(cleaned);
            if (decoded.Length == 0)
            {
                failureReason = "Empty data URI payload";
                return false;
            }

            if (decoded.Length > maxBytes)
            {
                failureReason = "Data URI exceeds size limit";
                return false;
            }

            bytes = decoded;
            return true;
        }
        catch (FormatException)
        {
            failureReason = "Invalid base64 data URI";
            return false;
        }
    }

    private static bool TryDecodePercentEncoded(ReadOnlySpan<char> payload, int maxBytes, out byte[]? bytes, out string? failureReason)
    {
        bytes = null;
        failureReason = null;

        try
        {
            string unescaped = Uri.UnescapeDataString(payload.ToString());
            int byteCount = Encoding.UTF8.GetByteCount(unescaped);
            if (byteCount == 0)
            {
                failureReason = "Empty data URI payload";
                return false;
            }

            if (byteCount > maxBytes)
            {
                failureReason = "Data URI exceeds size limit";
                return false;
            }

            bytes = Encoding.UTF8.GetBytes(unescaped);
            return true;
        }
        catch (UriFormatException)
        {
            failureReason = "Invalid percent-encoded data URI";
            return false;
        }
    }
}
