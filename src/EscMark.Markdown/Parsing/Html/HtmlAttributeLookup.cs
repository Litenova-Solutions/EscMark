using System.Globalization;
using EscMark.Html.Abstractions.Nodes;
using EscMark.Markdown.Abstractions.Parsing;

namespace EscMark.Markdown.Parsing.Html;

/// <summary>
/// Reads typed attribute values, alignment hints, pixel dimensions, and <c>srcset</c> URLs from parsed <see cref="HtmlNode.Element"/> attributes.
/// </summary>
internal sealed class HtmlAttributeLookup
{
    public bool TryGet(IReadOnlyList<HtmlAttribute> attributes, string name, out string value)
    {
        for (int i = 0; i < attributes.Count; i++)
        {
            if (attributes[i].Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                value = attributes[i].Value;
                return true;
            }
        }

        value = string.Empty;
        return false;
    }

    public bool TryGetPixelDimension(IReadOnlyList<HtmlAttribute> attributes, string name, out int pixels)
    {
        pixels = 0;
        if (!TryGet(attributes, name, out string raw))
        {
            return false;
        }

        ReadOnlySpan<char> trimmed = raw.AsSpan().Trim();
        if (trimmed.EndsWith("px", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[..^2].Trim();
        }

        return int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out pixels) && pixels > 0;
    }

    public bool IsAlignCenter(IReadOnlyList<HtmlAttribute> attributes)
        => TryGet(attributes, "align", out string align)
            && align.Equals("center", StringComparison.OrdinalIgnoreCase);

    public TableAlignment ParseTableAlignment(IReadOnlyList<HtmlAttribute> attributes)
    {
        if (!TryGet(attributes, "align", out string align))
        {
            return TableAlignment.Left;
        }

        if (align.Equals("center", StringComparison.OrdinalIgnoreCase))
        {
            return TableAlignment.Center;
        }

        if (align.Equals("right", StringComparison.OrdinalIgnoreCase))
        {
            return TableAlignment.Right;
        }

        return TableAlignment.Left;
    }

    public string ExtractFirstSrcsetUrl(string srcset)
    {
        int comma = srcset.IndexOf(',');
        string first = comma >= 0 ? srcset[..comma] : srcset;
        first = first.Trim();
        int space = first.IndexOfAny([' ', '\t']);
        return space >= 0 ? first[..space] : first;
    }
}
