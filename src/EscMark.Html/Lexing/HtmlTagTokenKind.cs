namespace EscMark.Html.Lexing;

/// <summary>
/// Kind of lexed HTML tag token.
/// </summary>
internal enum HtmlTagTokenKind : byte
{
    Open,
    Close,
    SelfClosing,
    Comment,
}
