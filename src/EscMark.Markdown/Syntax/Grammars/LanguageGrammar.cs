using System.Collections.Frozen;

namespace EscMark.Markdown.Syntax;

/// <summary>
/// Declarative lexical rules for a single programming language, with zero-allocation span keyword tables.
/// </summary>
internal sealed class LanguageGrammar
{
    private readonly FrozenSet<string> _keywords;
    private readonly FrozenSet<string> _types;

    /// <summary>
    /// Gets the span lookup for language keywords.
    /// </summary>
    public FrozenSet<string>.AlternateLookup<ReadOnlySpan<char>> KeywordLookup { get; }

    /// <summary>
    /// Gets the span lookup for built-in types and literals.
    /// </summary>
    public FrozenSet<string>.AlternateLookup<ReadOnlySpan<char>> TypeLookup { get; }

    /// <summary>
    /// Gets the single-line comment prefix (such as <c>//</c>, <c>#</c>, or <c>--</c>), if any.
    /// </summary>
    public string? LineComment { get; init; }

    /// <summary>
    /// Gets the declarative lexical feature flags for this language.
    /// </summary>
    public LexicalFeatures Features { get; init; }

    /// <summary>
    /// Gets whether <c>/* ... */</c> comments are recognized.
    /// </summary>
    public bool SupportsBlockComments => (Features & LexicalFeatures.SlashStarBlockComments) != 0;

    /// <summary>
    /// Gets whether single-quoted strings or chars are recognized.
    /// </summary>
    public bool SupportsSingleQuoteStrings => (Features & LexicalFeatures.SingleQuoteStrings) != 0;

    /// <summary>
    /// Gets whether backtick-delimited strings are recognized.
    /// </summary>
    public bool SupportsBacktickStrings => (Features & LexicalFeatures.BacktickStrings) != 0;

    /// <summary>
    /// Gets whether this grammar applies TypeScript-specific identifier rules.
    /// </summary>
    public bool IsTypeScript { get; init; }

    /// <summary>
    /// Initializes a new <see cref="LanguageGrammar"/> with precomputed frozen lookup sets.
    /// </summary>
    public LanguageGrammar(string[] keywords, string[] types, string? lineComment, LexicalFeatures features, bool isTypeScript = false)
    {
        StringComparer comparer = (features & LexicalFeatures.CaseInsensitiveKeywords) != 0
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal;
        _keywords = keywords.ToFrozenSet(comparer);
        _types = types.ToFrozenSet(comparer);
        KeywordLookup = _keywords.GetAlternateLookup<ReadOnlySpan<char>>();
        TypeLookup = _types.GetAlternateLookup<ReadOnlySpan<char>>();
        LineComment = lineComment;
        Features = features;
        IsTypeScript = isTypeScript;
    }
}
