using System.Collections.Frozen;
using EscMark.Html.Abstractions.Nodes;

namespace EscMark.Html.Lexing;

/// <summary>
/// Zero-allocation classification tables for HTML5 tag kinds, void tags, CommonMark block tags, and container tags.
/// </summary>
internal sealed class HtmlTagRegistry
{
    private static readonly FrozenDictionary<string, HtmlTagKind> KnownTags =
        new Dictionary<string, HtmlTagKind>(StringComparer.OrdinalIgnoreCase)
        {
            ["div"] = HtmlTagKind.Div,
            ["p"] = HtmlTagKind.P,
            ["center"] = HtmlTagKind.Center,
            ["section"] = HtmlTagKind.Section,
            ["article"] = HtmlTagKind.Article,
            ["header"] = HtmlTagKind.Header,
            ["footer"] = HtmlTagKind.Footer,
            ["figure"] = HtmlTagKind.Figure,
            ["figcaption"] = HtmlTagKind.Figcaption,
            ["main"] = HtmlTagKind.Main,
            ["h1"] = HtmlTagKind.H1,
            ["h2"] = HtmlTagKind.H2,
            ["h3"] = HtmlTagKind.H3,
            ["h4"] = HtmlTagKind.H4,
            ["h5"] = HtmlTagKind.H5,
            ["h6"] = HtmlTagKind.H6,
            ["ul"] = HtmlTagKind.Ul,
            ["ol"] = HtmlTagKind.Ol,
            ["li"] = HtmlTagKind.Li,
            ["blockquote"] = HtmlTagKind.Blockquote,
            ["table"] = HtmlTagKind.Table,
            ["thead"] = HtmlTagKind.Thead,
            ["tbody"] = HtmlTagKind.Tbody,
            ["tfoot"] = HtmlTagKind.Tfoot,
            ["tr"] = HtmlTagKind.Tr,
            ["th"] = HtmlTagKind.Th,
            ["td"] = HtmlTagKind.Td,
            ["details"] = HtmlTagKind.Details,
            ["summary"] = HtmlTagKind.Summary,
            ["picture"] = HtmlTagKind.Picture,
            ["source"] = HtmlTagKind.Source,
            ["img"] = HtmlTagKind.Img,
            ["a"] = HtmlTagKind.A,
            ["strong"] = HtmlTagKind.Strong,
            ["b"] = HtmlTagKind.B,
            ["em"] = HtmlTagKind.Em,
            ["i"] = HtmlTagKind.I,
            ["code"] = HtmlTagKind.Code,
            ["kbd"] = HtmlTagKind.Kbd,
            ["del"] = HtmlTagKind.Del,
            ["s"] = HtmlTagKind.S,
            ["u"] = HtmlTagKind.U,
            ["ins"] = HtmlTagKind.Ins,
            ["mark"] = HtmlTagKind.Mark,
            ["span"] = HtmlTagKind.Span,
            ["sub"] = HtmlTagKind.Sub,
            ["sup"] = HtmlTagKind.Sup,
            ["br"] = HtmlTagKind.Br,
            ["hr"] = HtmlTagKind.Hr,
            ["pre"] = HtmlTagKind.Pre,
            ["script"] = HtmlTagKind.Script,
            ["style"] = HtmlTagKind.Style,
            ["noscript"] = HtmlTagKind.Noscript,
            ["dl"] = HtmlTagKind.Dl,
            ["dt"] = HtmlTagKind.Dt,
            ["dd"] = HtmlTagKind.Dd,
            ["caption"] = HtmlTagKind.Caption,
        }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenDictionary<string, HtmlTagKind>.AlternateLookup<ReadOnlySpan<char>> KnownTagLookup =
        KnownTags.GetAlternateLookup<ReadOnlySpan<char>>();

    private static readonly FrozenSet<string> VoidTags =
        new[] { "br", "hr", "img", "source", "input", "meta", "link", "wbr" }
            .ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenSet<string>.AlternateLookup<ReadOnlySpan<char>> VoidTagLookup =
        VoidTags.GetAlternateLookup<ReadOnlySpan<char>>();

    private static readonly FrozenSet<string> BlockTags =
        new[]
        {
            "address", "article", "aside", "base", "basefont", "blockquote", "body", "caption", "center", "col",
            "colgroup", "dd", "details", "dialog", "dir", "div", "dl", "dt", "fieldset", "figcaption", "figure",
            "footer", "form", "frame", "frameset", "h1", "h2", "h3", "h4", "h5", "h6", "head", "header", "hr",
            "html", "iframe", "img", "legend", "li", "link", "main", "menu", "menuitem", "nav", "noframes", "ol",
            "optgroup", "option", "p", "param", "picture", "pre", "script", "search", "section", "style",
            "summary", "table", "tbody", "td", "tfoot", "th", "thead", "title", "tr", "track", "ul", "br",
        }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenSet<string>.AlternateLookup<ReadOnlySpan<char>> BlockTagLookup =
        BlockTags.GetAlternateLookup<ReadOnlySpan<char>>();

    public HtmlTagKind Classify(ReadOnlySpan<char> tagName)
        => KnownTagLookup.TryGetValue(tagName, out HtmlTagKind kind) ? kind : HtmlTagKind.Unknown;

    public bool IsVoidTag(ReadOnlySpan<char> tagName)
        => VoidTagLookup.Contains(tagName);

    public bool IsBlockTag(ReadOnlySpan<char> tagName)
        => BlockTagLookup.Contains(tagName);

    public bool IsMultiLineContainer(HtmlTagKind kind) => kind is
        HtmlTagKind.Div or
        HtmlTagKind.Center or
        HtmlTagKind.Picture or
        HtmlTagKind.Table or
        HtmlTagKind.Figure or
        HtmlTagKind.Details or
        HtmlTagKind.Dl or
        HtmlTagKind.Pre;

    public bool IsIgnoredElement(HtmlTagKind kind) => kind is
        HtmlTagKind.Script or
        HtmlTagKind.Style or
        HtmlTagKind.Noscript;

    public bool IsInlineFormattedTag(HtmlTagKind kind) => kind is
        HtmlTagKind.Strong or
        HtmlTagKind.B or
        HtmlTagKind.Em or
        HtmlTagKind.I or
        HtmlTagKind.Code or
        HtmlTagKind.Kbd or
        HtmlTagKind.Del or
        HtmlTagKind.S or
        HtmlTagKind.U or
        HtmlTagKind.Ins or
        HtmlTagKind.Mark or
        HtmlTagKind.Span or
        HtmlTagKind.Sub or
        HtmlTagKind.Sup or
        HtmlTagKind.A;
}
