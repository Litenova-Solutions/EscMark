using System.Collections.Frozen;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Syntax;
using EscMark.Markdown.Styling;
using EscMark.Markdown.Syntax.Tokenizers;

namespace EscMark.Markdown.Syntax;

/// <summary>
/// Registry-backed, zero-allocation syntax highlighter dispatching each <see cref="SyntaxLanguage"/> to its <see cref="ILanguageTokenizer"/>.
/// </summary>
internal sealed class SyntaxHighlighter
{
    private readonly FrozenDictionary<SyntaxLanguage, ILanguageTokenizer> _tokenizers;

    public SyntaxHighlighter()
    {
        MarkupTokenizer markup = new();
        YamlTomlTokenizer config = new();

        _tokenizers = new Dictionary<SyntaxLanguage, ILanguageTokenizer>
        {
            [SyntaxLanguage.CSharp] = new CSharpTokenizer(),
            [SyntaxLanguage.TypeScript] = new EcmaScriptTokenizer(LanguageGrammarCatalog.TypeScript),
            [SyntaxLanguage.JavaScript] = new EcmaScriptTokenizer(LanguageGrammarCatalog.JavaScript),
            [SyntaxLanguage.Rust] = new GrammarDrivenTokenizer(LanguageGrammarCatalog.Rust),
            [SyntaxLanguage.Go] = new GrammarDrivenTokenizer(LanguageGrammarCatalog.Go),
            [SyntaxLanguage.Python] = new GrammarDrivenTokenizer(LanguageGrammarCatalog.Python),
            [SyntaxLanguage.Sql] = new GrammarDrivenTokenizer(LanguageGrammarCatalog.Sql),
            [SyntaxLanguage.Bash] = new GrammarDrivenTokenizer(LanguageGrammarCatalog.Bash),
            [SyntaxLanguage.Css] = new GrammarDrivenTokenizer(LanguageGrammarCatalog.Css),
            [SyntaxLanguage.Diff] = new DiffTokenizer(),
            [SyntaxLanguage.Json] = new JsonTokenizer(),
            [SyntaxLanguage.Yaml] = config,
            [SyntaxLanguage.Toml] = config,
            [SyntaxLanguage.Html] = markup,
            [SyntaxLanguage.Xml] = markup,
            [SyntaxLanguage.Markdown] = new MarkdownFenceTokenizer(),
        }.ToFrozenDictionary();
    }

    public HighlightedLine HighlightLine(
        ReadOnlyMemory<char> line,
        SyntaxLanguage language,
        SyntaxLineState state,
        SpanSlabArena arena,
        int sourceOffsetBase = -1)
    {
        if (_tokenizers.TryGetValue(language, out ILanguageTokenizer? tokenizer))
        {
            return tokenizer.TokenizeLine(line, state, arena, sourceOffsetBase);
        }

        if (line.IsEmpty)
        {
            return new HighlightedLine { Spans = ReadOnlyMemory<StyledSpan>.Empty, NextState = state };
        }

        SourceRange? range = sourceOffsetBase >= 0 ? new SourceRange(sourceOffsetBase, line.Length) : null;
        return new HighlightedLine
        {
            Spans = arena.Single(new StyledSpan(line, SyntaxPalette.Plain, null, range)),
            NextState = state,
        };
    }

    public StyledTextRow[] HighlightBlock(string code, SyntaxLanguage language, SpanSlabArena arena)
    {
        ArgumentNullException.ThrowIfNull(code);

        if (code.Length == 0)
        {
            return [];
        }

        List<StyledTextRow> rows = [];
        SyntaxLineState state = SyntaxLineState.Initial;
        ReadOnlyMemory<char> codeMem = code.AsMemory();
        ReadOnlySpan<char> span = code.AsSpan();
        int pos = 0;

        while (pos <= span.Length)
        {
            int nl = span[pos..].IndexOf('\n');
            int lineEnd = nl < 0 ? span.Length : pos + nl;
            int contentEnd = lineEnd > pos && span[lineEnd - 1] == '\r' ? lineEnd - 1 : lineEnd;
            HighlightedLine result = HighlightLine(codeMem.Slice(pos, contentEnd - pos), language, state, arena);
            state = result.NextState;
            rows.Add(new StyledTextRow { Spans = result.Spans });

            if (nl < 0)
            {
                break;
            }

            pos = lineEnd + 1;
        }

        if (rows.Count > 1 && rows[^1].Spans.IsEmpty && code.EndsWith('\n'))
        {
            rows.RemoveAt(rows.Count - 1);
        }

        return [.. rows];
    }
}
