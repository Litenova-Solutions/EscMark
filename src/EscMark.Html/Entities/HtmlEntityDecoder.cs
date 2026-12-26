using System.Globalization;
using System.Text;
using EscMark.Html.Abstractions.Scanning;

namespace EscMark.Html.Entities;

/// <summary>
/// Decodes HTML5 named character references and decimal or hexadecimal numeric entities without allocations on non-entity text.
/// </summary>
internal sealed class HtmlEntityDecoder : IHtmlEntityDecoder
{
    private readonly HtmlNamedEntityTable _namedEntities;

    public HtmlEntityDecoder(HtmlNamedEntityTable namedEntities)
    {
        ArgumentNullException.ThrowIfNull(namedEntities);
        _namedEntities = namedEntities;
    }

    public bool TryDecode(ReadOnlySpan<char> input, out int consumed, out string decoded)
    {
        consumed = 0;
        decoded = string.Empty;
        if (input.Length < 3 || input[0] != '&')
        {
            return false;
        }

        int maxScan = Math.Min(input.Length, 32);
        int semi = input[1..maxScan].IndexOf(';');
        if (semi <= 0)
        {
            return false;
        }

        ReadOnlySpan<char> body = input.Slice(1, semi);
        if (body[0] == '#')
        {
            if (TryDecodeNumeric(body[1..], out string numDecoded))
            {
                consumed = semi + 2;
                decoded = numDecoded;
                return true;
            }

            return false;
        }

        if (_namedEntities.TryGetValue(body, out string named))
        {
            consumed = semi + 2;
            decoded = named;
            return true;
        }

        return false;
    }

    public string Decode(ReadOnlySpan<char> text)
    {
        if (text.IndexOf('&') < 0)
        {
            return text.ToString();
        }

        var sb = new StringBuilder(text.Length);
        int i = 0;
        while (i < text.Length)
        {
            if (text[i] == '&' && TryDecode(text[i..], out int consumed, out string decoded))
            {
                sb.Append(decoded);
                i += consumed;
            }
            else
            {
                sb.Append(text[i++]);
            }
        }

        return sb.ToString();
    }

    private static bool TryDecodeNumeric(ReadOnlySpan<char> body, out string decoded)
    {
        decoded = string.Empty;
        if (body.IsEmpty)
        {
            return false;
        }

        int codePoint;
        if (body[0] is 'x' or 'X')
        {
            ReadOnlySpan<char> hex = body[1..];
            if (hex.IsEmpty || hex.Length > 6 || !int.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out codePoint))
            {
                return false;
            }
        }
        else
        {
            if (body.Length > 7 || !int.TryParse(body, NumberStyles.None, CultureInfo.InvariantCulture, out codePoint))
            {
                return false;
            }
        }

        if (codePoint <= 0 || codePoint > 0x10FFFF || (codePoint >= 0xD800 && codePoint <= 0xDFFF))
        {
            decoded = "\uFFFD";
            return true;
        }

        decoded = char.ConvertFromUtf32(codePoint);
        return true;
    }
}
