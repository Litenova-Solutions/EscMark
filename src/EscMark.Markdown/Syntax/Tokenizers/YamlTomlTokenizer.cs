using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Markdown.Abstractions.Syntax;
using EscMark.Markdown.Styling;

namespace EscMark.Markdown.Syntax.Tokenizers;

/// <summary>
/// Tokenizes single YAML or TOML configuration lines.
/// </summary>
internal sealed class YamlTomlTokenizer : ILanguageTokenizer
{
    public HighlightedLine TokenizeLine(ReadOnlySpan<char> line, SyntaxLineState state)
    {
        if (line.IsEmpty)
        {
            return new HighlightedLine { Spans = [], NextState = state };
        }

        ReadOnlySpan<char> trimmed = line.TrimStart();
        if (trimmed.StartsWith('#'))
        {
            return SingleSpan(line, SyntaxPalette.Comment, state);
        }

        if (trimmed.StartsWith('[') && trimmed.TrimEnd().EndsWith(']'))
        {
            return SingleSpan(line, SyntaxPalette.DiffHeader, state);
        }

        int sep = line.IndexOfAny(':', '=');
        if (sep <= 0)
        {
            return SingleSpan(line, SyntaxPalette.Plain, state);
        }

        List<StyledSpan> spans =
        [
            new StyledSpan(line[..sep].ToString(), SyntaxPalette.Property),
            new StyledSpan(line[sep..(sep + 1)].ToString(), SyntaxPalette.Plain),
        ];

        ReadOnlySpan<char> rest = line[(sep + 1)..];
        if (!rest.IsEmpty)
        {
            spans.Add(new StyledSpan(rest.ToString(), ClassifyValue(rest.Trim())));
        }

        return new HighlightedLine { Spans = spans, NextState = state };
    }

    private static TextStyle ClassifyValue(ReadOnlySpan<char> trimmed)
    {
        if (trimmed is "true" or "false" or "null")
        {
            return SyntaxPalette.Keyword;
        }

        if (trimmed.Length > 0 && trimmed[0] is '"' or '\'')
        {
            return SyntaxPalette.String;
        }

        if (trimmed.Length > 0 && char.IsAsciiDigit(trimmed[0]))
        {
            return SyntaxPalette.Number;
        }

        return SyntaxPalette.Plain;
    }

    private static HighlightedLine SingleSpan(ReadOnlySpan<char> line, TextStyle style, SyntaxLineState state)
        => new()
        {
            Spans = [new StyledSpan(line.ToString(), style)],
            NextState = state,
        };
}
