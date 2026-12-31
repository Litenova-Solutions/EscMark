using System.Text.RegularExpressions;

namespace EscMark.Diagrams.Mermaid.Class;

internal sealed class ClassParser
{
    private static readonly Regex ClassStartRegex = new(@"^class\s+([A-Za-z0-9_~<>]+)\s*\{?$", RegexOptions.Compiled);
    private static readonly Regex StereotypeRegex = new(@"^<<\s*(.+?)\s*>>$", RegexOptions.Compiled);
    private static readonly Regex MemberLineRegex = new(@"^([A-Za-z0-9_]+)\s*:\s*(.+)$", RegexOptions.Compiled);
    private static readonly Regex RelationRegex = new(
        @"^([A-Za-z0-9_]+)(?:\s+""([^""]+)"")?\s*(<\|--|--\|>|<\|\.\.|\.\.\|>|\*--|--\*|o--|--o|-->|<--|\.\.>|\<\.\.|--|\.\.)\s*(?:""([^""]+)""\s+)?([A-Za-z0-9_]+)(?:\s*:\s*(.+))?$",
        RegexOptions.Compiled);

    private readonly MermaidTextHelper _text;

    public ClassParser(MermaidTextHelper text)
    {
        _text = text;
    }

    public ClassDocument Parse(IReadOnlyList<string> lines)
    {
        var doc = new ClassDocument();
        ClassDefinition? currentClass = null;

        for (var i = 1; i < lines.Count; i++)
        {
            var line = lines[i];

            if (currentClass is not null)
            {
                if (string.Equals(line, "}", StringComparison.Ordinal))
                {
                    currentClass = null;
                    continue;
                }

                var stereoMatch = StereotypeRegex.Match(line);
                if (stereoMatch.Success)
                {
                    currentClass.Stereotype = stereoMatch.Groups[1].Value.Trim();
                    continue;
                }

                AddMember(currentClass, line);
                continue;
            }

            if (line.StartsWith("class ", StringComparison.OrdinalIgnoreCase))
            {
                var startMatch = ClassStartRegex.Match(line);
                if (startMatch.Success)
                {
                    var name = startMatch.Groups[1].Value.Trim();
                    var def = EnsureClass(doc, name);
                    if (line.EndsWith('{'))
                    {
                        currentClass = def;
                    }

                    continue;
                }
            }

            var relMatch = RelationRegex.Match(line);
            if (relMatch.Success)
            {
                var fromName = relMatch.Groups[1].Value.Trim();
                var fromCard = relMatch.Groups[2].Success ? relMatch.Groups[2].Value.Trim() : null;
                var op = relMatch.Groups[3].Value;
                var toCard = relMatch.Groups[4].Success ? relMatch.Groups[4].Value.Trim() : null;
                var toName = relMatch.Groups[5].Value.Trim();
                var label = relMatch.Groups[6].Success ? _text.UnquoteLabel(relMatch.Groups[6].Value) : null;

                EnsureClass(doc, fromName);
                EnsureClass(doc, toName);

                var (kind, markerOnStart) = op switch
                {
                    "<|--" => (ClassRelationKind.Inheritance, true),
                    "--|>" => (ClassRelationKind.Inheritance, false),
                    "<|.." => (ClassRelationKind.Realization, true),
                    "..|>" => (ClassRelationKind.Realization, false),
                    "*--" => (ClassRelationKind.Composition, true),
                    "--*" => (ClassRelationKind.Composition, false),
                    "o--" => (ClassRelationKind.Aggregation, true),
                    "--o" => (ClassRelationKind.Aggregation, false),
                    "<--" => (ClassRelationKind.Association, true),
                    "-->" => (ClassRelationKind.Association, false),
                    "<.." => (ClassRelationKind.Dependency, true),
                    "..>" => (ClassRelationKind.Dependency, false),
                    ".." => (ClassRelationKind.DashedLink, false),
                    _ => (ClassRelationKind.Link, false)
                };

                doc.Relations.Add(new ClassRelation
                {
                    FromId = fromName,
                    ToId = toName,
                    Kind = kind,
                    FromCardinality = fromCard,
                    ToCardinality = toCard,
                    Label = label,
                    MarkerOnStart = markerOnStart
                });
                continue;
            }

            var memberMatch = MemberLineRegex.Match(line);
            if (memberMatch.Success)
            {
                var cls = EnsureClass(doc, memberMatch.Groups[1].Value.Trim());
                var member = memberMatch.Groups[2].Value.Trim();
                var stereo = StereotypeRegex.Match(member);
                if (stereo.Success)
                {
                    cls.Stereotype = stereo.Groups[1].Value.Trim();
                }
                else
                {
                    AddMember(cls, member);
                }
            }
        }

        return doc;
    }

    private static ClassDefinition EnsureClass(ClassDocument doc, string name)
    {
        if (!doc.ClassMap.TryGetValue(name, out var def))
        {
            def = new ClassDefinition { Name = name };
            doc.ClassMap[name] = def;
            doc.Classes.Add(def);
        }

        return def;
    }

    private static void AddMember(ClassDefinition def, string raw)
    {
        var trimmed = raw.Trim();
        if (trimmed.Length == 0)
        {
            return;
        }

        var isMethod = trimmed.Contains('(') && trimmed.Contains(')');
        var member = new ClassMember { Text = trimmed, IsMethod = isMethod };
        if (isMethod)
        {
            def.Methods.Add(member);
        }
        else
        {
            def.Fields.Add(member);
        }
    }
}
