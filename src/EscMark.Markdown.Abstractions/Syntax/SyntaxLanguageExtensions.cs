using System.Collections.Frozen;

namespace EscMark.Markdown.Abstractions.Syntax;

/// <summary>
/// Resolves fenced code block info strings into <see cref="SyntaxLanguage"/> values without allocations.
/// </summary>
public static class SyntaxLanguageExtensions
{
    private static readonly FrozenDictionary<string, SyntaxLanguage> Aliases =
        new Dictionary<string, SyntaxLanguage>(StringComparer.OrdinalIgnoreCase)
        {
            ["cs"] = SyntaxLanguage.CSharp,
            ["csharp"] = SyntaxLanguage.CSharp,
            ["c#"] = SyntaxLanguage.CSharp,
            ["rs"] = SyntaxLanguage.Rust,
            ["rust"] = SyntaxLanguage.Rust,
            ["go"] = SyntaxLanguage.Go,
            ["golang"] = SyntaxLanguage.Go,
            ["py"] = SyntaxLanguage.Python,
            ["python"] = SyntaxLanguage.Python,
            ["js"] = SyntaxLanguage.JavaScript,
            ["javascript"] = SyntaxLanguage.JavaScript,
            ["jsx"] = SyntaxLanguage.JavaScript,
            ["mjs"] = SyntaxLanguage.JavaScript,
            ["ts"] = SyntaxLanguage.TypeScript,
            ["typescript"] = SyntaxLanguage.TypeScript,
            ["tsx"] = SyntaxLanguage.TypeScript,
            ["json"] = SyntaxLanguage.Json,
            ["jsonc"] = SyntaxLanguage.Json,
            ["yml"] = SyntaxLanguage.Yaml,
            ["yaml"] = SyntaxLanguage.Yaml,
            ["toml"] = SyntaxLanguage.Toml,
            ["sql"] = SyntaxLanguage.Sql,
            ["sh"] = SyntaxLanguage.Bash,
            ["bash"] = SyntaxLanguage.Bash,
            ["zsh"] = SyntaxLanguage.Bash,
            ["shell"] = SyntaxLanguage.Bash,
            ["md"] = SyntaxLanguage.Markdown,
            ["markdown"] = SyntaxLanguage.Markdown,
            ["html"] = SyntaxLanguage.Html,
            ["htm"] = SyntaxLanguage.Html,
            ["css"] = SyntaxLanguage.Css,
            ["scss"] = SyntaxLanguage.Css,
            ["xml"] = SyntaxLanguage.Xml,
            ["csproj"] = SyntaxLanguage.Xml,
            ["props"] = SyntaxLanguage.Xml,
            ["slnx"] = SyntaxLanguage.Xml,
            ["diff"] = SyntaxLanguage.Diff,
            ["patch"] = SyntaxLanguage.Diff,
        }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenDictionary<string, SyntaxLanguage>.AlternateLookup<ReadOnlySpan<char>> SpanAliases =
        Aliases.GetAlternateLookup<ReadOnlySpan<char>>();

    extension(SyntaxLanguage)
    {
        /// <summary>
        /// Parses a fenced code language tag (for example <c>csharp</c> or <c>rs</c>) into a <see cref="SyntaxLanguage"/>.
        /// </summary>
        /// <param name="tag">Language tag text from a fenced code block.</param>
        /// <returns>The resolved <see cref="SyntaxLanguage"/>, or <see cref="SyntaxLanguage.PlainText"/> if unrecognized.</returns>
        public static SyntaxLanguage Parse(ReadOnlySpan<char> tag)
        {
            ReadOnlySpan<char> trimmed = tag.Trim();
            if (trimmed.IsEmpty)
            {
                return SyntaxLanguage.PlainText;
            }

            int space = trimmed.IndexOf(' ');
            if (space > 0)
            {
                trimmed = trimmed[..space];
            }

            return SpanAliases.TryGetValue(trimmed, out SyntaxLanguage language)
                ? language
                : SyntaxLanguage.PlainText;
        }
    }
}
