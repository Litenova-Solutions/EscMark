using System.Text;

namespace EscMark.Markdown.Layout.Blocks;

/// <summary>
/// Generates GitHub-style anchor slugs from plain heading titles.
/// </summary>
internal sealed class HeadingSlugifier
{
    internal static string Slugify(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return string.Empty;
        }

        StringBuilder sb = new(title.Length);
        bool prevHyphen = false;
        for (int i = 0; i < title.Length; i++)
        {
            char c = char.ToLowerInvariant(title[i]);
            if (char.IsLetterOrDigit(c))
            {
                sb.Append(c);
                prevHyphen = false;
            }
            else if (c is ' ' or '-' or '_')
            {
                if (sb.Length > 0 && !prevHyphen)
                {
                    sb.Append('-');
                    prevHyphen = true;
                }
            }
        }

        while (sb.Length > 0 && sb[^1] == '-')
        {
            sb.Length--;
        }

        return sb.ToString();
    }
}
