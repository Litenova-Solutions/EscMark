using EscMark.Markdown.Abstractions.Syntax;

namespace EscMark.Markdown.Syntax;

/// <summary>
/// Immutable persistent lexical state carried across line boundaries during syntax or Markdown highlighting.
/// </summary>
internal readonly record struct SyntaxLineState(
    bool InCodeFence = false,
    char FenceMarker = '\0',
    int FenceLength = 0,
    SyntaxLanguage FenceLanguage = SyntaxLanguage.PlainText,
    bool InBlockComment = false)
{
    public static SyntaxLineState Initial => default;

    public SyntaxLineState WithBlockComment(bool inBlockComment)
        => this with { InBlockComment = inBlockComment };

    public SyntaxLineState EnterCodeFence(char marker, int length, SyntaxLanguage language)
        => new(InCodeFence: true, FenceMarker: marker, FenceLength: length, FenceLanguage: language, InBlockComment: false);

    public SyntaxLineState ExitCodeFence() => Initial;
}
