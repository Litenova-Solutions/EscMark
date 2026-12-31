using System.Globalization;
using System.Text.RegularExpressions;

namespace EscMark.Diagrams.Mermaid.Pie;

internal sealed class PieParser
{
    private static readonly Regex SliceRegex = new(@"^""([^""]+)""\s*:\s*([0-9]+(?:\.[0-9]+)?)$", RegexOptions.Compiled);
    private readonly MermaidTextHelper _text;

    public PieParser(MermaidTextHelper text)
    {
        _text = text;
    }

    public PieDocument Parse(IReadOnlyList<string> lines)
    {
        var doc = new PieDocument();
        string header = lines[0];
        if (header.Contains("showData", StringComparison.OrdinalIgnoreCase))
        {
            doc.ShowData = true;
        }

        int inlineTitleIdx = header.IndexOf("title ", StringComparison.OrdinalIgnoreCase);
        if (inlineTitleIdx >= 0)
        {
            doc.Title = _text.UnquoteLabel(header[(inlineTitleIdx + 6)..].Trim());
        }

        for (var i = 1; i < lines.Count; i++)
        {
            var line = lines[i];
            if (line.StartsWith("title ", StringComparison.OrdinalIgnoreCase))
            {
                doc.Title = _text.UnquoteLabel(line["title ".Length..]);
                continue;
            }

            if (string.Equals(line, "showData", StringComparison.OrdinalIgnoreCase))
            {
                doc.ShowData = true;
                continue;
            }

            var match = SliceRegex.Match(line);
            if (match.Success &&
                double.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var val) &&
                val >= 0)
            {
                doc.Slices.Add(new PieSlice
                {
                    Label = _text.UnquoteLabel(match.Groups[1].Value),
                    Value = val
                });
            }
        }

        return doc;
    }
}
