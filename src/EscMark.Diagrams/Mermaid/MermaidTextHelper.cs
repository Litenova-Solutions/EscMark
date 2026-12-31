using System.Text.RegularExpressions;

namespace EscMark.Diagrams.Mermaid;

internal sealed class MermaidTextHelper
{
    private static readonly Regex BrTagRegex = new(@"<br\s*/?>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex HtmlTagRegex = new(@"<[^>]+>", RegexOptions.Compiled);

    public IReadOnlyList<string> SplitLines(string source)
    {
        var normalized = source.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var rawLines = normalized.Split('\n');
        var result = new List<string>(rawLines.Length);
        var inFrontMatter = false;

        for (var i = 0; i < rawLines.Length; i++)
        {
            var trimmed = rawLines[i].Trim();
            if (i == 0 && string.Equals(trimmed, "---", StringComparison.Ordinal))
            {
                inFrontMatter = true;
                continue;
            }

            if (inFrontMatter)
            {
                if (string.Equals(trimmed, "---", StringComparison.Ordinal))
                {
                    inFrontMatter = false;
                }

                continue;
            }

            if (trimmed.StartsWith("%%", StringComparison.Ordinal))
            {
                continue;
            }

            var commentIndex = trimmed.IndexOf("%%", StringComparison.Ordinal);
            if (commentIndex >= 0 && !IsInsideQuotes(trimmed, commentIndex))
            {
                trimmed = trimmed[..commentIndex].Trim();
            }

            if (trimmed.Length == 0)
            {
                continue;
            }

            result.Add(trimmed);
        }

        return result;
    }

    public string UnquoteLabel(string raw)
    {
        var trimmed = raw.Trim();
        if (trimmed.Length >= 2)
        {
            if ((trimmed[0] == '"' && trimmed[^1] == '"') ||
                (trimmed[0] == '\'' && trimmed[^1] == '\''))
            {
                trimmed = trimmed[1..^1];
            }
        }

        trimmed = trimmed.Replace("#quot;", "\"", StringComparison.OrdinalIgnoreCase);
        trimmed = trimmed.Replace("&quot;", "\"", StringComparison.OrdinalIgnoreCase);
        trimmed = trimmed.Replace("&amp;", "&", StringComparison.OrdinalIgnoreCase);
        trimmed = trimmed.Replace("&lt;", "<", StringComparison.OrdinalIgnoreCase);
        trimmed = trimmed.Replace("&gt;", ">", StringComparison.OrdinalIgnoreCase);
        return trimmed.Trim();
    }

    public IReadOnlyList<string> SplitLabelLines(string raw)
    {
        var unquoted = UnquoteLabel(raw);
        var withNewlines = BrTagRegex.Replace(unquoted, "\n");
        var stripped = HtmlTagRegex.Replace(withNewlines, string.Empty);
        var parts = stripped.Split('\n');
        var lines = new List<string>(parts.Length);
        foreach (var part in parts)
        {
            var trimmed = part.Trim();
            if (trimmed.Length > 0)
            {
                lines.Add(trimmed);
            }
        }

        return lines.Count > 0 ? lines : [stripped.Trim()];
    }

    private static bool IsInsideQuotes(string text, int index)
    {
        var inDouble = false;
        for (var i = 0; i < index; i++)
        {
            if (text[i] == '"' && (i == 0 || text[i - 1] != '\\'))
            {
                inDouble = !inDouble;
            }
        }

        return inDouble;
    }
}
