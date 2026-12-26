using EscMark.Html.Abstractions.Nodes;

namespace EscMark.Html.Lexing;

/// <summary>
/// Zero-allocation span-backed HTML tag or comment token produced by <see cref="HtmlTagLexer"/>.
/// </summary>
internal readonly ref struct HtmlTagToken
{
    public required HtmlTagTokenKind Kind { get; init; }

    public required ReadOnlySpan<char> Name { get; init; }

    public required HtmlTagKind TagKind { get; init; }

    public required ReadOnlySpan<char> Attributes { get; init; }

    public required int Start { get; init; }

    public required int End { get; init; }
}
