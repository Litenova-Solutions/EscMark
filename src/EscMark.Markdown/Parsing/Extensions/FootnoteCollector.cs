using EscMark.Markdown.Tables;

namespace EscMark.Markdown.Parsing.Extensions;

/// <summary>
/// Pre-scans GFM footnote definitions (<c>[^id]: text</c>) and tracks inline reference numbering.
/// </summary>
internal sealed class FootnoteCollector
{
    public static FootnoteCollector Empty { get; } = new(null);

    private readonly Dictionary<string, FootnoteDefinition>? _definitions;
    private readonly List<string> _referencedOrder = [];
    private readonly Dictionary<string, int> _assignedNumbers = new(StringComparer.OrdinalIgnoreCase);

    private FootnoteCollector(Dictionary<string, FootnoteDefinition>? definitions)
    {
        _definitions = definitions;
    }

    public bool IsEmpty => _definitions is null || _definitions.Count == 0;

    public bool HasReferencedFootnotes => _referencedOrder.Count > 0;

    public static FootnoteCollector Scan(string markdown, out HashSet<int>? definitionLines)
    {
        definitionLines = null;
        if (markdown.AsSpan().IndexOf("[^", StringComparison.Ordinal) < 0)
        {
            return Empty;
        }

        Dictionary<string, FootnoteDefinition>? defs = null;
        ReadOnlySpan<char> src = markdown.AsSpan();
        int pos = 0;
        int lineIdx = 0;
        bool inFence = false;
        char fenceChar = '\0';
        int fenceLen = 0;

        while (pos < src.Length)
        {
            int nl = src[pos..].IndexOf('\n');
            int lineEnd = nl < 0 ? src.Length : pos + nl;
            int contentEnd = lineEnd > pos && src[lineEnd - 1] == '\r' ? lineEnd - 1 : lineEnd;
            ReadOnlySpan<char> line = src[pos..contentEnd];

            if (inFence)
            {
                if (GfmTableSyntax.IsFenceClose(line, fenceChar, fenceLen))
                {
                    inFence = false;
                }
            }
            else if (GfmTableSyntax.TryMatchFenceOpen(line, out char ch, out int len))
            {
                inFence = true;
                fenceChar = ch;
                fenceLen = len;
            }
            else if (TryParseDefinition(line, pos, out string id, out int textStart, out int textLength))
            {
                defs ??= new Dictionary<string, FootnoteDefinition>(StringComparer.OrdinalIgnoreCase);
                definitionLines ??= [];
                defs.TryAdd(id, new FootnoteDefinition(id, textStart, textLength, pos, lineIdx + 1));
                definitionLines.Add(lineIdx);
            }

            if (nl < 0)
            {
                break;
            }

            pos = lineEnd + 1;
            lineIdx++;
        }

        return defs is null ? Empty : new FootnoteCollector(defs);
    }

    public bool TryRegisterReference(ReadOnlySpan<char> idSpan, out int number, out string normalizedId)
    {
        number = 0;
        normalizedId = string.Empty;
        if (_definitions is null || _definitions.Count == 0 || idSpan.IsEmpty)
        {
            return false;
        }

        string id = idSpan.ToString();
        if (!_definitions.ContainsKey(id))
        {
            return false;
        }

        normalizedId = id;
        if (_assignedNumbers.TryGetValue(id, out int existing))
        {
            number = existing;
            return true;
        }

        number = _referencedOrder.Count + 1;
        _assignedNumbers[id] = number;
        _referencedOrder.Add(id);
        return true;
    }

    public IReadOnlyList<FootnoteDefinition> GetOrderedDefinitions()
    {
        if (_definitions is null || _referencedOrder.Count == 0)
        {
            return [];
        }

        List<FootnoteDefinition> result = new(_referencedOrder.Count);
        for (int i = 0; i < _referencedOrder.Count; i++)
        {
            if (_definitions.TryGetValue(_referencedOrder[i], out FootnoteDefinition def))
            {
                result.Add(def);
            }
        }

        return result;
    }

    private static bool TryParseDefinition(
        ReadOnlySpan<char> line,
        int lineStartOffset,
        out string id,
        out int textStart,
        out int textLength)
    {
        id = string.Empty;
        textStart = 0;
        textLength = 0;

        int indent = 0;
        while (indent < line.Length && indent < 3 && line[indent] == ' ')
        {
            indent++;
        }

        if (indent + 4 >= line.Length || line[indent] != '[' || line[indent + 1] != '^')
        {
            return false;
        }

        int close = line[(indent + 2)..].IndexOf("]:", StringComparison.Ordinal);
        if (close <= 0)
        {
            return false;
        }

        ReadOnlySpan<char> rawId = line.Slice(indent + 2, close);
        if (rawId.Contains(' ') || rawId.Contains('\t') || rawId.Contains('[') || rawId.Contains(']'))
        {
            return false;
        }

        int bodyStart = indent + 2 + close + 2;
        while (bodyStart < line.Length && line[bodyStart] is ' ' or '\t')
        {
            bodyStart++;
        }

        int bodyEnd = line.Length;
        while (bodyEnd > bodyStart && line[bodyEnd - 1] is ' ' or '\t')
        {
            bodyEnd--;
        }

        id = rawId.ToString();
        textStart = lineStartOffset + bodyStart;
        textLength = bodyEnd - bodyStart;
        return true;
    }

    internal readonly record struct FootnoteDefinition(
        string Id,
        int TextStart,
        int TextLength,
        int SourceOffset,
        int SourceLine);
}
