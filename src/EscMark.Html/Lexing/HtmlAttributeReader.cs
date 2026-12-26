using EscMark.Html.Abstractions.Nodes;
using EscMark.Html.Abstractions.Scanning;

namespace EscMark.Html.Lexing;

/// <summary>
/// Parses quoted, unquoted, and boolean HTML attributes with entity decoding.
/// </summary>
internal sealed class HtmlAttributeReader
{
    private readonly IHtmlEntityDecoder _entities;

    public HtmlAttributeReader(IHtmlEntityDecoder entities)
    {
        ArgumentNullException.ThrowIfNull(entities);
        _entities = entities;
    }

    public IReadOnlyList<HtmlAttribute> ReadAll(ReadOnlySpan<char> rawAttributes)
    {
        if (rawAttributes.IsWhiteSpace())
        {
            return [];
        }

        List<HtmlAttribute> result = [];
        int i = 0;
        while (TryReadNext(rawAttributes, ref i, out ReadOnlySpan<char> name, out ReadOnlySpan<char> rawValue))
        {
            result.Add(new HtmlAttribute(name.ToString(), _entities.Decode(rawValue)));
        }

        return result;
    }

    public bool TryGetAttribute(ReadOnlySpan<char> rawAttributes, string attributeName, out string value)
    {
        value = string.Empty;
        int i = 0;
        while (TryReadNext(rawAttributes, ref i, out ReadOnlySpan<char> name, out ReadOnlySpan<char> rawValue))
        {
            if (name.Equals(attributeName.AsSpan(), StringComparison.OrdinalIgnoreCase))
            {
                value = _entities.Decode(rawValue);
                return true;
            }
        }

        return false;
    }

    private static bool TryReadNext(
        ReadOnlySpan<char> attrs,
        ref int index,
        out ReadOnlySpan<char> name,
        out ReadOnlySpan<char> rawValue)
    {
        name = ReadOnlySpan<char>.Empty;
        rawValue = ReadOnlySpan<char>.Empty;

        while (index < attrs.Length && (char.IsWhiteSpace(attrs[index]) || attrs[index] == '/'))
        {
            index++;
        }

        if (index >= attrs.Length)
        {
            return false;
        }

        int nameStart = index;
        while (index < attrs.Length && !char.IsWhiteSpace(attrs[index]) && attrs[index] != '=' && attrs[index] != '/')
        {
            index++;
        }

        name = attrs.Slice(nameStart, index - nameStart);
        while (index < attrs.Length && char.IsWhiteSpace(attrs[index]))
        {
            index++;
        }

        if (index < attrs.Length && attrs[index] == '=')
        {
            index++;
            while (index < attrs.Length && char.IsWhiteSpace(attrs[index]))
            {
                index++;
            }

            if (index < attrs.Length && attrs[index] is '"' or '\'')
            {
                char quote = attrs[index++];
                int valStart = index;
                int relEnd = attrs[index..].IndexOf(quote);
                if (relEnd >= 0)
                {
                    rawValue = attrs.Slice(valStart, relEnd);
                    index += relEnd + 1;
                }
                else
                {
                    rawValue = attrs[valStart..];
                    index = attrs.Length;
                }
            }
            else
            {
                int valStart = index;
                while (index < attrs.Length && !char.IsWhiteSpace(attrs[index]))
                {
                    index++;
                }

                rawValue = attrs.Slice(valStart, index - valStart);
            }
        }

        return !name.IsEmpty;
    }
}
