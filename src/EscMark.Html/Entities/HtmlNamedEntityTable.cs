using System.Collections.Frozen;

namespace EscMark.Html.Entities;

/// <summary>
/// Read-only lookup table of common HTML5 named character references supporting zero-allocation span lookups.
/// </summary>
internal sealed class HtmlNamedEntityTable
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

    public bool TryGetValue(ReadOnlySpan<char> entityName, out string value)
    {
        if (NamedLookup.TryGetValue(entityName, out string? found))
        {
            value = found;
            return true;
        }

        value = string.Empty;
        return false;
    }
}
