using System.Collections.Frozen;
using System.Globalization;

namespace EscMark.Markdown.Parsing;

/// <summary>
/// Decodes common HTML5 named character references and numeric entities without allocations on non-entity text.
/// </summary>
internal static class HtmlEntityDecoder
{
    private static readonly FrozenDictionary<string, string> NamedEntities =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["amp"] = "&",
            ["lt"] = "<",
            ["gt"] = ">",
            ["quot"] = "\"",
            ["apos"] = "'",
            ["nbsp"] = "\u00A0",
            ["middot"] = "\u00B7",
            ["bull"] = "\u2022",
            ["copy"] = "\u00A9",
            ["reg"] = "\u00AE",
            ["trade"] = "\u2122",
            ["mdash"] = "\u2014",
            ["ndash"] = "\u2013",
            ["hellip"] = "\u2026",
            ["lsquo"] = "\u2018",
            ["rsquo"] = "\u2019",
            ["ldquo"] = "\u201C",
            ["rdquo"] = "\u201D",
            ["laquo"] = "\u00AB",
            ["raquo"] = "\u00BB",
            ["times"] = "\u00D7",
            ["divide"] = "\u00F7",
            ["plusmn"] = "\u00B1",
            ["deg"] = "\u00B0",
            ["sect"] = "\u00A7",
            ["para"] = "\u00B6",
            ["euro"] = "\u20AC",
            ["pound"] = "\u00A3",
            ["yen"] = "\u00A5",
            ["cent"] = "\u00A2",
            ["larr"] = "\u2190",
            ["uarr"] = "\u2191",
            ["rarr"] = "\u2192",
            ["darr"] = "\u2193",
            ["harr"] = "\u2194",
            ["check"] = "\u2713",
            ["cross"] = "\u2717",
            ["ensp"] = "\u2002",
            ["emsp"] = "\u2003",
            ["thinsp"] = "\u2009",
        }.ToFrozenDictionary(StringComparer.Ordinal);

    private static readonly FrozenDictionary<string, string>.AlternateLookup<ReadOnlySpan<char>> NamedLookup =
        NamedEntities.GetAlternateLookup<ReadOnlySpan<char>>();

    /// <summary>
    /// Attempts to decode an HTML entity starting at <paramref name="span"/>[0] (which must be '&amp;').
    /// </summary>
    internal static bool TryDecode(ReadOnlySpan<char> span, out int consumed, out string decoded)
    {
        consumed = 0;
        decoded = string.Empty;
        if (span.Length < 3 || span[0] != '&')
        {
            return false;
        }

        int maxScan = Math.Min(span.Length, 32);
        int semi = span[1..maxScan].IndexOf(';');
        if (semi <= 0)
        {
            return false;
        }

        ReadOnlySpan<char> body = span.Slice(1, semi);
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

        if (NamedLookup.TryGetValue(body, out string? named))
        {
            consumed = semi + 2;
            decoded = named;
            return true;
        }

        return false;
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
