using EscMark.Markdown.Abstractions.Parsing;

namespace EscMark.Markdown.Tables;

/// <summary>
/// Parsed alignment metadata for a single GFM table delimiter cell.
/// </summary>
/// <param name="Alignment">Semantic column alignment.</param>
/// <param name="ExplicitLeftColon">Whether the source delimiter cell included a leading colon.</param>
internal readonly record struct GfmColumnAlignment(TableAlignment Alignment, bool ExplicitLeftColon);

/// <summary>
/// Single source of truth for GFM pipe-table syntax detection, fence matching, and row splitting.
/// </summary>
internal static class GfmTableSyntax
{
    internal static bool IsPotentialRow(ReadOnlySpan<char> line)
    {
        ReadOnlySpan<char> trimmed = line.Trim();
        return trimmed.Length > 0 && trimmed.Contains('|');
    }

    internal static bool IsDelimiterRow(ReadOnlySpan<char> line)
    {
        ReadOnlySpan<char> trimmed = line.Trim();
        if (trimmed.Length < 3 || !trimmed.Contains('|'))
        {
            return false;
        }

        int start = trimmed[0] == '|' ? 1 : 0;
        int end = trimmed.Length;
        if (end > start && trimmed[end - 1] == '|')
        {
            end--;
        }

        if (start >= end)
        {
            return false;
        }

        int cellCount = 0;
        int i = start;
        while (i <= end)
        {
            int pipe = i < end ? trimmed[i..end].IndexOf('|') : -1;
            int cellEnd = pipe < 0 ? end : i + pipe;
            if (!TryParseAlignment(trimmed[i..cellEnd], out _))
            {
                return false;
            }

            cellCount++;
            if (pipe < 0)
            {
                break;
            }

            i = cellEnd + 1;
        }

        return cellCount > 0;
    }

    internal static bool TryParseAlignment(ReadOnlySpan<char> cell, out GfmColumnAlignment columnAlignment)
    {
        ReadOnlySpan<char> s = cell.Trim();
        if (s.IsEmpty)
        {
            columnAlignment = default;
            return false;
        }

        bool leftColon = s[0] == ':';
        bool rightColon = s[^1] == ':';
        int dashStart = leftColon ? 1 : 0;
        int dashEnd = rightColon ? s.Length - 1 : s.Length;
        if (dashEnd <= dashStart)
        {
            columnAlignment = default;
            return false;
        }

        for (int i = dashStart; i < dashEnd; i++)
        {
            if (s[i] != '-')
            {
                columnAlignment = default;
                return false;
            }
        }

        TableAlignment alignment = (leftColon, rightColon) switch
        {
            (true, true) => TableAlignment.Center,
            (false, true) => TableAlignment.Right,
            _ => TableAlignment.Left,
        };
        columnAlignment = new GfmColumnAlignment(alignment, leftColon && !rightColon);
        return true;
    }

    internal static bool TryMatchFenceOpen(ReadOnlySpan<char> line, out char marker, out int length)
    {
        ReadOnlySpan<char> trimmed = line.TrimStart();
        if (trimmed.Length >= 3 && trimmed[0] is '`' or '~')
        {
            char candidate = trimmed[0];
            int count = 0;
            while (count < trimmed.Length && trimmed[count] == candidate)
            {
                count++;
            }

            if (count >= 3)
            {
                marker = candidate;
                length = count;
                return true;
            }
        }

        marker = '\0';
        length = 0;
        return false;
    }

    internal static bool IsFenceClose(ReadOnlySpan<char> line, char openMarker, int openLength)
    {
        ReadOnlySpan<char> trimmed = line.Trim();
        if (trimmed.Length < openLength || trimmed[0] != openMarker)
        {
            return false;
        }

        for (int i = 0; i < trimmed.Length; i++)
        {
            if (trimmed[i] != openMarker)
            {
                return false;
            }
        }

        return true;
    }

    internal static string ExtractLeadingPrefix(string line)
    {
        int i = 0;
        while (i < line.Length && (line[i] == ' ' || line[i] == '\t' || line[i] == '>'))
        {
            i++;
        }

        return i > 0 ? line[..i] : string.Empty;
    }

    internal static List<string> SplitRow(ReadOnlySpan<char> trimmed)
    {
        int start = 0;
        int end = trimmed.Length;
        if (start < end && trimmed[start] == '|')
        {
            start++;
        }

        if (end > start && trimmed[end - 1] == '|' && (end - 2 < start || trimmed[end - 2] != '\\'))
        {
            end--;
        }

        List<string> cells = [];
        int cellStart = start;
        bool inCode = false;

        for (int i = start; i < end; i++)
        {
            char ch = trimmed[i];
            if (ch == '`')
            {
                inCode = !inCode;
            }
            else if (ch == '\\' && i + 1 < end)
            {
                i++;
            }
            else if (ch == '|' && !inCode)
            {
                cells.Add(trimmed[cellStart..i].Trim().ToString());
                cellStart = i + 1;
            }
        }

        cells.Add(trimmed[cellStart..end].Trim().ToString());
        return cells;
    }
}
