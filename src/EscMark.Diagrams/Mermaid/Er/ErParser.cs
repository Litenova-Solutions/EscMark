using System.Text.RegularExpressions;

namespace EscMark.Diagrams.Mermaid.Er;

internal sealed class ErParser
{
    private static readonly Regex EntityBlockStartRegex = new(@"^([A-Za-z0-9_\-]+)\s*\{$", RegexOptions.Compiled);
    private static readonly Regex AttributeRegex = new(@"^(\S+)\s+(\S+)(?:\s+(PK|FK|UK(?:,\s*(?:PK|FK|UK))*))?(?:\s+""([^""]*)"")?$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RelationshipRegex = new(
        @"^([A-Za-z0-9_\-]+)\s*(\|\||\|o|o\||\}o|o\{|\}\||\|\{)(--|\.\.)(\|\||\|o|o\||\}o|o\{|\}\||\|\{)\s*([A-Za-z0-9_\-]+)\s*:\s*(.+)$",
        RegexOptions.Compiled);

    private readonly MermaidTextHelper _text;

    public ErParser(MermaidTextHelper text)
    {
        _text = text;
    }

    public ErDocument Parse(IReadOnlyList<string> lines)
    {
        var doc = new ErDocument();
        ErEntity? currentEntity = null;

        for (var i = 1; i < lines.Count; i++)
        {
            var line = lines[i];

            if (currentEntity is not null)
            {
                if (string.Equals(line, "}", StringComparison.Ordinal))
                {
                    currentEntity = null;
                    continue;
                }

                var attrMatch = AttributeRegex.Match(line);
                if (attrMatch.Success)
                {
                    currentEntity.Attributes.Add(new ErAttribute
                    {
                        DataType = attrMatch.Groups[1].Value.Trim(),
                        Name = attrMatch.Groups[2].Value.Trim(),
                        KeyFlags = attrMatch.Groups[3].Success ? attrMatch.Groups[3].Value.Trim().ToUpperInvariant() : null,
                        Comment = attrMatch.Groups[4].Success ? attrMatch.Groups[4].Value.Trim() : null
                    });
                }

                continue;
            }

            var blockMatch = EntityBlockStartRegex.Match(line);
            if (blockMatch.Success)
            {
                currentEntity = EnsureEntity(doc, blockMatch.Groups[1].Value.Trim());
                continue;
            }

            var relMatch = RelationshipRegex.Match(line);
            if (relMatch.Success)
            {
                var left = relMatch.Groups[1].Value.Trim();
                var leftCard = ParseCardinality(relMatch.Groups[2].Value);
                var isIdentifying = string.Equals(relMatch.Groups[3].Value, "--", StringComparison.Ordinal);
                var rightCard = ParseCardinality(relMatch.Groups[4].Value);
                var right = relMatch.Groups[5].Value.Trim();
                var label = _text.UnquoteLabel(relMatch.Groups[6].Value);

                EnsureEntity(doc, left);
                EnsureEntity(doc, right);

                doc.Relationships.Add(new ErRelationship
                {
                    LeftEntity = left,
                    RightEntity = right,
                    LeftCardinality = leftCard,
                    RightCardinality = rightCard,
                    IsIdentifying = isIdentifying,
                    Label = label
                });
            }
        }

        return doc;
    }

    private static ErEntity EnsureEntity(ErDocument doc, string name)
    {
        if (!doc.EntityMap.TryGetValue(name, out var entity))
        {
            entity = new ErEntity { Name = name };
            doc.EntityMap[name] = entity;
            doc.Entities.Add(entity);
        }

        return entity;
    }

    private static ErCardinality ParseCardinality(string token)
    {
        return token switch
        {
            "||" => ErCardinality.ExactlyOne,
            "|o" or "o|" => ErCardinality.ZeroOrOne,
            "}o" or "o{" => ErCardinality.ZeroOrMore,
            "}|" or "|{" => ErCardinality.OneOrMore,
            _ => ErCardinality.ExactlyOne
        };
    }
}
