using System.Globalization;
using EscMark.Html.Abstractions.Nodes;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Parsing.Extensions;

namespace EscMark.Markdown.Parsing.Html;

/// <summary>
/// Reads typed attribute values, alignment hints, pixel/percent dimensions, and <c>srcset</c> URLs from parsed <see cref="HtmlNode.Element"/> attributes.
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

    public bool HasAttribute(IReadOnlyList<HtmlAttribute> attributes, string name)
    {
        for (int i = 0; i < attributes.Count; i++)
        {
            if (attributes[i].Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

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
        if (trimmed.EndsWith('%'))
        {
            return false;
        }

        if (trimmed.EndsWith("px", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[..^2].Trim();
        }

        return int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out pixels) && pixels > 0;
    }

    public bool TryGetPercentDimension(IReadOnlyList<HtmlAttribute> attributes, string name, out int percent)
    {
        percent = 0;
        if (!TryGet(attributes, name, out string raw))
        {
            return false;
        }

        ReadOnlySpan<char> trimmed = raw.AsSpan().Trim();
        if (!trimmed.EndsWith('%'))
        {
            return false;
        }

        trimmed = trimmed[..^1].Trim();
        return int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out percent)
            && percent is > 0 and <= 100;
    }

    public bool TryGetIntAttribute(IReadOnlyList<HtmlAttribute> attributes, string name, out int value)
    {
        value = 0;
        if (!TryGet(attributes, name, out string raw))
        {
            return false;
        }

        return int.TryParse(raw.AsSpan().Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    public bool IsAlignCenter(IReadOnlyList<HtmlAttribute> attributes)
        => TryGet(attributes, "align", out string align)
            && align.Equals("center", StringComparison.OrdinalIgnoreCase);

    public TextAlignment ParseTextAlignment(IReadOnlyList<HtmlAttribute> attributes, TextAlignment inherited = TextAlignment.Left)
    {
        if (!TryGet(attributes, "align", out string align))
        {
            return inherited;
        }

        if (align.Equals("center", StringComparison.OrdinalIgnoreCase))
        {
            return TextAlignment.Center;
        }

        if (align.Equals("right", StringComparison.OrdinalIgnoreCase))
        {
            return TextAlignment.Right;
        }

        if (align.Equals("left", StringComparison.OrdinalIgnoreCase))
        {
            return TextAlignment.Left;
        }

        return inherited;
    }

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
