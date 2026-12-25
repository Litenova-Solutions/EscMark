namespace EscMark.Markdown.Parsing;

/// <summary>
/// Collects and resolves CommonMark link reference definitions (<c>[label]: url</c>) when present in a document.
/// </summary>
internal sealed class LinkReferenceMap
{
    public static LinkReferenceMap Empty { get; } = new(null);

    private readonly Dictionary<string, string>? _map;

    private LinkReferenceMap(Dictionary<string, string>? map)
    {
        _map = map;
    }

    public bool IsEmpty => _map is null || _map.Count == 0;

    public bool TryGetUrl(ReadOnlySpan<char> label, out string url)
    {
        if (_map is null || _map.Count == 0)
        {
            url = string.Empty;
            return false;
        }

        string key = NormalizeLabel(label);
        if (key.Length > 0 && _map.TryGetValue(key, out string? found))
        {
            url = found;
            return true;
        }

        url = string.Empty;
        return false;
    }

    public static LinkReferenceMap Scan(string markdown, out HashSet<int>? definitionLines)
    {
        definitionLines = null;
        if (markdown.AsSpan().IndexOf("]:", StringComparison.Ordinal) < 0)
        {
            return Empty;
        }

        Dictionary<string, string>? map = null;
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
                if (Tables.GfmTableSyntax.IsFenceClose(line, fenceChar, fenceLen))
                {
                    inFence = false;
                }
            }
            else if (Tables.GfmTableSyntax.TryMatchFenceOpen(line, out char ch, out int len))
            {
                inFence = true;
                fenceChar = ch;
                fenceLen = len;
            }
            else if (TryParseDefinition(line, out string key, out string url))
            {
                map ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                definitionLines ??= [];
                map.TryAdd(key, url);
                definitionLines.Add(lineIdx);
            }

            if (nl < 0)
            {
                break;
            }

            pos = lineEnd + 1;
            lineIdx++;
        }

        return map is null ? Empty : new LinkReferenceMap(map);
    }

    private static bool TryParseDefinition(ReadOnlySpan<char> line, out string key, out string url)
    {
        key = string.Empty;
        url = string.Empty;

        int indent = 0;
        while (indent < line.Length && indent < 3 && line[indent] == ' ')
        {
            indent++;
        }

        if (indent >= line.Length || line[indent] != '[')
        {
            return false;
        }

        int close = line[(indent + 1)..].IndexOf("]:", StringComparison.Ordinal);
        if (close <= 0)
        {
            return false;
        }

        ReadOnlySpan<char> rawLabel = line.Slice(indent + 1, close);
        if (rawLabel.Contains('['))
        {
            return false;
        }

        ReadOnlySpan<char> rest = line[(indent + 1 + close + 2)..].Trim();
        if (rest.IsEmpty)
        {
            return false;
        }

        ReadOnlySpan<char> dest;
        if (rest[0] == '<')
        {
            int gt = rest[1..].IndexOf('>');
            if (gt < 0)
            {
                return false;
            }

            dest = rest.Slice(1, gt);
        }
        else
        {
            int sp = rest.IndexOfAny(' ', '\t');
            dest = sp < 0 ? rest : rest[..sp];
        }

        if (dest.IsEmpty)
        {
            return false;
        }

        key = NormalizeLabel(rawLabel);
        if (key.Length == 0)
        {
            return false;
        }

        url = dest.ToString();
        return true;
    }

    private static string NormalizeLabel(ReadOnlySpan<char> label)
    {
        ReadOnlySpan<char> trimmed = label.Trim();
        if (trimmed.IsEmpty)
        {
            return string.Empty;
        }

        bool needsCollapse = false;
        bool prevWs = false;
        for (int i = 0; i < trimmed.Length; i++)
        {
            bool ws = char.IsWhiteSpace(trimmed[i]);
            if (ws && (prevWs || trimmed[i] != ' '))
            {
                needsCollapse = true;
                break;
            }

            prevWs = ws;
        }

        if (!needsCollapse)
        {
            return trimmed.ToString();
        }

        Span<char> buf = trimmed.Length <= 256 ? stackalloc char[trimmed.Length] : new char[trimmed.Length];
        int outPos = 0;
        prevWs = false;
        for (int i = 0; i < trimmed.Length; i++)
        {
            if (char.IsWhiteSpace(trimmed[i]))
            {
                if (!prevWs)
                {
                    buf[outPos++] = ' ';
                    prevWs = true;
                }
            }
            else
            {
                buf[outPos++] = trimmed[i];
                prevWs = false;
            }
        }

        return new string(buf[..outPos]);
    }
}
