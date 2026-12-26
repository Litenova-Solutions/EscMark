using EscMark.Html.Abstractions;
using EscMark.Html.Abstractions.Nodes;
using EscMark.Html.Lexing;

namespace EscMark.Html.Parsing;

/// <summary>
/// Builds immutable <see cref="HtmlFragment"/> node trees from source slices while preserving relative source offsets and line offsets.
/// </summary>
internal sealed class HtmlTreeBuilder
{
    private readonly HtmlTagLexer _lexer;
    private readonly HtmlAttributeReader _attributes;
    private readonly HtmlTagRegistry _registry;

    public HtmlTreeBuilder(HtmlTagLexer lexer, HtmlAttributeReader attributes, HtmlTagRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(lexer);
        ArgumentNullException.ThrowIfNull(attributes);
        ArgumentNullException.ThrowIfNull(registry);
        _lexer = lexer;
        _attributes = attributes;
        _registry = registry;
    }

    public HtmlFragment Build(ReadOnlyMemory<char> source, HtmlParseOptions options)
    {
        if (source.IsEmpty)
        {
            return HtmlFragment.Empty;
        }

        List<HtmlNode> nodes = ParseRange(source, 0, source.Length, initialLineOffset: 0, options);
        return new HtmlFragment
        {
            Source = source,
            Nodes = nodes,
        };
    }

    private List<HtmlNode> ParseRange(
        ReadOnlyMemory<char> fullSource,
        int rangeStart,
        int rangeLength,
        int initialLineOffset,
        HtmlParseOptions options)
    {
        List<HtmlNode> nodes = [];
        ReadOnlySpan<char> slice = fullSource.Span.Slice(rangeStart, rangeLength);
        int pos = 0;
        int lineOffset = initialLineOffset;
        int textStart = -1;
        int textLineOffset = initialLineOffset;

        while (pos < slice.Length)
        {
            int relLt = slice[pos..].IndexOf('<');
            if (relLt < 0)
            {
                if (textStart < 0)
                {
                    textStart = pos;
                    textLineOffset = lineOffset;
                }

                lineOffset += CountNewlines(slice[pos..]);
                pos = slice.Length;
                break;
            }

            if (relLt > 0)
            {
                if (textStart < 0)
                {
                    textStart = pos;
                    textLineOffset = lineOffset;
                }

                lineOffset += CountNewlines(slice.Slice(pos, relLt));
                pos += relLt;
            }

            if (!_lexer.TryReadTag(slice, pos, out HtmlTagToken token, out int nextPos))
            {
                if (textStart < 0)
                {
                    textStart = pos;
                    textLineOffset = lineOffset;
                }

                pos++;
                continue;
            }

            FlushText(fullSource, rangeStart, ref textStart, pos, textLineOffset, nodes);

            int tokenLineOffset = lineOffset;
            if (token.Kind == HtmlTagTokenKind.Comment)
            {
                if (options.PreserveComments)
                {
                    int innerStart = token.Start + 4;
                    int innerEnd = token.End >= innerStart + 3 && slice.Slice(token.End - 3, 3).SequenceEqual("-->")
                        ? token.End - 3
                        : token.End;
                    nodes.Add(new HtmlNode.Comment
                    {
                        SourceOffset = rangeStart + token.Start,
                        SourceLength = token.End - token.Start,
                        SourceLineOffset = tokenLineOffset,
                        Content = fullSource.Slice(rangeStart + innerStart, Math.Max(0, innerEnd - innerStart)),
                    });
                }

                lineOffset += CountNewlines(slice[pos..nextPos]);
                pos = nextPos;
                continue;
            }

            if (token.Kind == HtmlTagTokenKind.Close)
            {
                lineOffset += CountNewlines(slice[pos..nextPos]);
                pos = nextPos;
                continue;
            }

            if (options.StripIgnoredElements && _registry.IsIgnoredElement(token.TagKind))
            {
                int afterSkip = token.Kind == HtmlTagTokenKind.Open
                    && _lexer.FindMatchingCloseTag(slice, nextPos, token.Name, out _, out int closeEnd)
                    ? closeEnd
                    : nextPos;
                lineOffset += CountNewlines(slice[pos..afterSkip]);
                pos = afterSkip;
                continue;
            }

            if (token.Kind == HtmlTagTokenKind.SelfClosing)
            {
                nodes.Add(new HtmlNode.Element
                {
                    SourceOffset = rangeStart + token.Start,
                    SourceLength = token.End - token.Start,
                    SourceLineOffset = tokenLineOffset,
                    TagName = token.Name.ToString(),
                    TagKind = token.TagKind,
                    Attributes = _attributes.ReadAll(token.Attributes),
                    Children = [],
                    IsSelfClosing = true,
                });
                lineOffset += CountNewlines(slice[pos..nextPos]);
                pos = nextPos;
                continue;
            }

            if (_lexer.FindMatchingCloseTag(slice, nextPos, token.Name, out int innerEndPos, out int afterClose))
            {
                int childLineOffset = tokenLineOffset + CountNewlines(slice[pos..nextPos]);
                List<HtmlNode> children = ParseRange(
                    fullSource,
                    rangeStart + nextPos,
                    innerEndPos - nextPos,
                    childLineOffset,
                    options);

                nodes.Add(new HtmlNode.Element
                {
                    SourceOffset = rangeStart + token.Start,
                    SourceLength = afterClose - token.Start,
                    SourceLineOffset = tokenLineOffset,
                    TagName = token.Name.ToString(),
                    TagKind = token.TagKind,
                    Attributes = _attributes.ReadAll(token.Attributes),
                    Children = children,
                    IsSelfClosing = false,
                });

                lineOffset += CountNewlines(slice[pos..afterClose]);
                pos = afterClose;
                continue;
            }

            lineOffset += CountNewlines(slice[pos..nextPos]);
            pos = nextPos;
        }

        FlushText(fullSource, rangeStart, ref textStart, pos, textLineOffset, nodes);
        return nodes;
    }

    private static void FlushText(
        ReadOnlyMemory<char> fullSource,
        int rangeStart,
        ref int textStart,
        int endPos,
        int lineOffset,
        List<HtmlNode> nodes)
    {
        if (textStart < 0 || endPos <= textStart)
        {
            textStart = -1;
            return;
        }

        int len = endPos - textStart;
        nodes.Add(new HtmlNode.Text
        {
            SourceOffset = rangeStart + textStart,
            SourceLength = len,
            SourceLineOffset = lineOffset,
            RawText = fullSource.Slice(rangeStart + textStart, len),
        });
        textStart = -1;
    }

    private static int CountNewlines(ReadOnlySpan<char> span)
    {
        int count = 0;
        for (int i = 0; i < span.Length; i++)
        {
            if (span[i] == '\n')
            {
                count++;
            }
        }

        return count;
    }
}
