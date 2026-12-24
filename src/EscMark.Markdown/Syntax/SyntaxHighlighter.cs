using System.Collections.Frozen;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Syntax;
using EscMark.Markdown.Styling;
using EscMark.Markdown.Syntax.Tokenizers;

namespace EscMark.Markdown.Syntax;

/// <summary>
/// Registry-backed, span-based syntax highlighter dispatching each <see cref="SyntaxLanguage"/> to its <see cref="ILanguageTokenizer"/>.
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

    public HighlightedLine HighlightLine(ReadOnlySpan<char> line, SyntaxLanguage language, SyntaxLineState state)
    {
        if (_tokenizers.TryGetValue(language, out ILanguageTokenizer? tokenizer))
        {
            return tokenizer.TokenizeLine(line, state);
        }

        IReadOnlyList<StyledSpan> spans = line.IsEmpty ? [] : [new StyledSpan(line.ToString(), SyntaxPalette.Plain)];
        return new HighlightedLine
        {
            Spans = spans,
            NextState = state,
        };
    }

    public IReadOnlyList<StyledTextRow> HighlightBlock(string code, SyntaxLanguage language)
    {
        ArgumentNullException.ThrowIfNull(code);

        List<StyledTextRow> rows = [];
        SyntaxLineState state = SyntaxLineState.Initial;

        foreach (ReadOnlySpan<char> line in code.AsSpan().EnumerateLines())
        {
            HighlightedLine result = HighlightLine(line, language, state);
            state = result.NextState;
            rows.Add(new StyledTextRow { Spans = result.Spans });
        }

        if (rows.Count > 1 && rows[^1].Spans.Count == 0 && code.EndsWith('\n'))
        {
            rows.RemoveAt(rows.Count - 1);
        }

        return rows;
    }

    public IReadOnlyList<StyledSpan> HighlightSingleLine(ReadOnlySpan<char> line, SyntaxLanguage language)
        => HighlightLine(line, language, SyntaxLineState.Initial).Spans;
}
