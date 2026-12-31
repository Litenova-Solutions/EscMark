using EscMark.Html.Abstractions.Scanning;
using EscMark.Html.Lexing;

namespace EscMark.Html.Parsing;

/// <summary>
/// CommonMark HTML block start detector, termination matcher, and balanced multiline container depth tracker.
/// </summary>
internal sealed class HtmlBlockScanner : IHtmlBlockScanner
{
    private readonly HtmlTagLexer _lexer;
    private readonly HtmlTagRegistry _registry;

    public HtmlBlockScanner(HtmlTagLexer lexer, HtmlTagRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(lexer);
        ArgumentNullException.ThrowIfNull(registry);
        _lexer = lexer;
        _registry = registry;
    }

    public bool TryDetectBlockStart(ReadOnlySpan<char> trimmedLine, out HtmlBlockBoundary boundary)
    {
        boundary = default;
        if (trimmedLine.Length < 2 || trimmedLine[0] != '<')
        {
            return false;
        }

        if (trimmedLine.StartsWith("<!--", StringComparison.Ordinal))
        {
            boundary = new HtmlBlockBoundary(HtmlBlockEndKind.CommentClose, null);
            return true;
        }

        if (trimmedLine.StartsWith("<?", StringComparison.Ordinal))
        {
            boundary = new HtmlBlockBoundary(HtmlBlockEndKind.ProcessingClose, null);
            return true;
        }

        if (trimmedLine.StartsWith("<![CDATA[", StringComparison.Ordinal))
        {
            boundary = new HtmlBlockBoundary(HtmlBlockEndKind.CDataClose, null);
            return true;
        }

        if (trimmedLine.Length >= 3 && trimmedLine[1] == '!' && char.IsAsciiLetter(trimmedLine[2]))
        {
            boundary = new HtmlBlockBoundary(HtmlBlockEndKind.AngleClose, null);
            return true;
        }

        int tagStart = trimmedLine[1] == '/' ? 2 : 1;
        if (tagStart >= trimmedLine.Length || !char.IsAsciiLetter(trimmedLine[tagStart]))
        {
            return false;
        }

        int tagEnd = tagStart;
        while (tagEnd < trimmedLine.Length && (char.IsAsciiLetterOrDigit(trimmedLine[tagEnd]) || trimmedLine[tagEnd] == '-'))
        {
            tagEnd++;
        }

        bool validDelimiter = tagEnd == trimmedLine.Length
            || trimmedLine[tagEnd] is ' ' or '\t' or '>' or '/';
        if (!validDelimiter)
        {
            return false;
        }

        ReadOnlySpan<char> tagName = trimmedLine[tagStart..tagEnd];
        if (!_registry.IsBlockTag(tagName))
        {
            if (trimmedLine[1] != '/'
                && tagName.Equals("a", StringComparison.OrdinalIgnoreCase)
                && _lexer.TryReadTag(trimmedLine, 0, out HtmlTagToken anchorToken, out int afterAnchor)
                && anchorToken.Kind == HtmlTagTokenKind.Open
                && IsAnchorBlockContent(trimmedLine[afterAnchor..]))
            {
                string? anchorContainer = UpdateContainerDepth(trimmedLine, anchorToken.Name, 0) > 0
                    ? anchorToken.Name.ToString()
                    : null;
                boundary = new HtmlBlockBoundary(HtmlBlockEndKind.BlankLine, anchorContainer);
                return true;
            }

            return false;
        }

        string? containerTag = null;
        if (_lexer.TryReadTag(trimmedLine, 0, out HtmlTagToken token, out _)
            && token.Kind == HtmlTagTokenKind.Open
            && _registry.IsMultiLineContainer(token.TagKind))
        {
            containerTag = token.Name.ToString();
        }

        boundary = new HtmlBlockBoundary(HtmlBlockEndKind.BlankLine, containerTag);
        return true;
    }

    private bool IsAnchorBlockContent(ReadOnlySpan<char> rest)
    {
        if (rest.Contains("<picture", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        bool sawImage = false;
        int pos = 0;
        while (pos < rest.Length)
        {
            while (pos < rest.Length && char.IsWhiteSpace(rest[pos]))
            {
                pos++;
            }

            if (pos >= rest.Length)
            {
                break;
            }

            if (rest[pos] != '<' || !_lexer.TryReadTag(rest, pos, out HtmlTagToken innerToken, out int next))
            {
                return false;
            }

            if (innerToken.Name.Equals("img", StringComparison.OrdinalIgnoreCase))
            {
                sawImage = true;
            }
            else if (!innerToken.Name.Equals("a", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            pos = next;
        }

        return sawImage;
    }

    public bool IsBlockEndLine(ReadOnlySpan<char> line, HtmlBlockEndKind endKind) => endKind switch
    {
        HtmlBlockEndKind.CommentClose => line.Contains("-->", StringComparison.Ordinal),
        HtmlBlockEndKind.ProcessingClose => line.Contains("?>", StringComparison.Ordinal),
        HtmlBlockEndKind.CDataClose => line.Contains("]]>", StringComparison.Ordinal),
        HtmlBlockEndKind.AngleClose => line.Contains('>'),
        _ => false,
    };

    public int UpdateContainerDepth(ReadOnlySpan<char> line, ReadOnlySpan<char> containerTag, int currentDepth)
    {
        int depth = currentDepth;
        int pos = 0;
        while (pos < line.Length)
        {
            int rel = line[pos..].IndexOf('<');
            if (rel < 0)
            {
                break;
            }

            pos += rel;
            if (!_lexer.TryReadTag(line, pos, out HtmlTagToken token, out int next))
            {
                pos++;
                continue;
            }

            if (token.Name.Equals(containerTag, StringComparison.OrdinalIgnoreCase))
            {
                if (token.Kind == HtmlTagTokenKind.Open)
                {
                    depth++;
                }
                else if (token.Kind == HtmlTagTokenKind.Close)
                {
                    depth--;
                }
            }

            pos = next;
        }

        return depth;
    }
}
