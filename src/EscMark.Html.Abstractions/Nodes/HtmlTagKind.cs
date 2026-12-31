namespace EscMark.Html.Abstractions.Nodes;

/// <summary>
/// Known HTML5 element tag kinds recognized for zero-allocation dispatch.
/// </summary>
public enum HtmlTagKind : byte
{
    /// <summary>An unrecognized or custom HTML element tag.</summary>
    Unknown = 0,

    /// <summary>Generic block container (<c>&lt;div&gt;</c>).</summary>
    Div,

    /// <summary>Paragraph container (<c>&lt;p&gt;</c>).</summary>
    P,

    /// <summary>Centered block container (<c>&lt;center&gt;</c>).</summary>
    Center,

    /// <summary>Section container (<c>&lt;section&gt;</c>).</summary>
    Section,

    /// <summary>Article container (<c>&lt;article&gt;</c>).</summary>
    Article,

    /// <summary>Header container (<c>&lt;header&gt;</c>).</summary>
    Header,

    /// <summary>Footer container (<c>&lt;footer&gt;</c>).</summary>
    Footer,

    /// <summary>Figure container (<c>&lt;figure&gt;</c>).</summary>
    Figure,

    /// <summary>Figure caption container (<c>&lt;figcaption&gt;</c>).</summary>
    Figcaption,

    /// <summary>Main content container (<c>&lt;main&gt;</c>).</summary>
    Main,

    /// <summary>Level 1 heading (<c>&lt;h1&gt;</c>).</summary>
    H1,

    /// <summary>Level 2 heading (<c>&lt;h2&gt;</c>).</summary>
    H2,

    /// <summary>Level 3 heading (<c>&lt;h3&gt;</c>).</summary>
    H3,

    /// <summary>Level 4 heading (<c>&lt;h4&gt;</c>).</summary>
    H4,

    /// <summary>Level 5 heading (<c>&lt;h5&gt;</c>).</summary>
    H5,

    /// <summary>Level 6 heading (<c>&lt;h6&gt;</c>).</summary>
    H6,

    /// <summary>Unordered list (<c>&lt;ul&gt;</c>).</summary>
    Ul,

    /// <summary>Ordered list (<c>&lt;ol&gt;</c>).</summary>
    Ol,

    /// <summary>List item (<c>&lt;li&gt;</c>).</summary>
    Li,

    /// <summary>Block quotation (<c>&lt;blockquote&gt;</c>).</summary>
    Blockquote,

    /// <summary>Table container (<c>&lt;table&gt;</c>).</summary>
    Table,

    /// <summary>Table header group (<c>&lt;thead&gt;</c>).</summary>
    Thead,

    /// <summary>Table body group (<c>&lt;tbody&gt;</c>).</summary>
    Tbody,

    /// <summary>Table footer group (<c>&lt;tfoot&gt;</c>).</summary>
    Tfoot,

    /// <summary>Table row (<c>&lt;tr&gt;</c>).</summary>
    Tr,

    /// <summary>Table header cell (<c>&lt;th&gt;</c>).</summary>
    Th,

    /// <summary>Table data cell (<c>&lt;td&gt;</c>).</summary>
    Td,

    /// <summary>Disclosure container (<c>&lt;details&gt;</c>).</summary>
    Details,

    /// <summary>Disclosure summary header (<c>&lt;summary&gt;</c>).</summary>
    Summary,

    /// <summary>Responsive image container (<c>&lt;picture&gt;</c>).</summary>
    Picture,

    /// <summary>Media source declaration (<c>&lt;source&gt;</c>).</summary>
    Source,

    /// <summary>Image element (<c>&lt;img&gt;</c>).</summary>
    Img,

    /// <summary>Hyperlink anchor (<c>&lt;a&gt;</c>).</summary>
    A,

    /// <summary>Strong emphasis (<c>&lt;strong&gt;</c>).</summary>
    Strong,

    /// <summary>Bold span (<c>&lt;b&gt;</c>).</summary>
    B,

    /// <summary>Emphasis (<c>&lt;em&gt;</c>).</summary>
    Em,

    /// <summary>Italic span (<c>&lt;i&gt;</c>).</summary>
    I,

    /// <summary>Inline code (<c>&lt;code&gt;</c>).</summary>
    Code,

    /// <summary>Keyboard input keycap (<c>&lt;kbd&gt;</c>).</summary>
    Kbd,

    /// <summary>Deleted text (<c>&lt;del&gt;</c>).</summary>
    Del,

    /// <summary>Strikethrough text (<c>&lt;s&gt;</c>).</summary>
    S,

    /// <summary>Underlined text (<c>&lt;u&gt;</c>).</summary>
    U,

    /// <summary>Inserted text (<c>&lt;ins&gt;</c>).</summary>
    Ins,

    /// <summary>Highlighted text (<c>&lt;mark&gt;</c>).</summary>
    Mark,

    /// <summary>Generic inline span (<c>&lt;span&gt;</c>).</summary>
    Span,

    /// <summary>Subscript text (<c>&lt;sub&gt;</c>).</summary>
    Sub,

    /// <summary>Superscript text (<c>&lt;sup&gt;</c>).</summary>
    Sup,

    /// <summary>Line break (<c>&lt;br&gt;</c>).</summary>
    Br,

    /// <summary>Thematic horizontal rule (<c>&lt;hr&gt;</c>).</summary>
    Hr,

    /// <summary>Preformatted text block (<c>&lt;pre&gt;</c>).</summary>
    Pre,

    /// <summary>Embedded script element (<c>&lt;script&gt;</c>).</summary>
    Script,

    /// <summary>Embedded stylesheet element (<c>&lt;style&gt;</c>).</summary>
    Style,

    /// <summary>Fallback noscript element (<c>&lt;noscript&gt;</c>).</summary>
    Noscript,

    /// <summary>Description list container (<c>&lt;dl&gt;</c>).</summary>
    Dl,

    /// <summary>Description term (<c>&lt;dt&gt;</c>).</summary>
    Dt,

    /// <summary>Description details (<c>&lt;dd&gt;</c>).</summary>
    Dd,

    /// <summary>Table caption (<c>&lt;caption&gt;</c>).</summary>
    Caption,
}
