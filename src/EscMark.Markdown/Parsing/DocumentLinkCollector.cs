using EscMark.Markdown.Abstractions.Parsing;

namespace EscMark.Markdown.Parsing;

/// <summary>
/// Collects and deduplicates hyperlinks discovered while parsing a Markdown document.
/// </summary>
internal sealed class DocumentLinkCollector
{
    private readonly List<DocumentLink> _links = [];

    internal void Add(string displayText, string url)
    {
        if (url.Length == 0)
        {
            return;
        }

        _links.Add(new DocumentLink
        {
            DisplayText = string.IsNullOrWhiteSpace(displayText) ? url : displayText,
            Url = url,
        });
    }

    internal List<DocumentLink> BuildUniqueList()
    {
        Dictionary<string, int> indexByUrl = new(StringComparer.Ordinal);
        List<DocumentLink> unique = [];

        foreach (DocumentLink link in _links)
        {
            if (indexByUrl.TryGetValue(link.Url, out int existingIndex))
            {
                if (unique[existingIndex].DisplayText == unique[existingIndex].Url && link.DisplayText != link.Url)
                {
                    unique[existingIndex] = link;
                }
            }
            else
            {
                indexByUrl[link.Url] = unique.Count;
                unique.Add(link);
            }
        }

        for (int i = 0; i < unique.Count; i++)
        {
            if (unique[i].DisplayText == unique[i].Url)
            {
                unique[i] = new DocumentLink
                {
                    DisplayText = UrlHumanizer.Humanize(unique[i].Url),
                    Url = unique[i].Url,
                };
            }
        }

        return unique;
    }
}
