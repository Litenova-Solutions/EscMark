namespace EscMark.Html.Abstractions.Scanning;

/// <summary>
/// Classification of an inline HTML construct matched inside prose text.
/// </summary>
public enum HtmlInlineMatchKind : byte
{
    /// <summary>An inline HTML comment (<c>&lt;!-- ... --&gt;</c>).</summary>
    Comment = 0,

    /// <summary>A self-closing or void inline tag (for example <c>&lt;br/&gt;</c>).</summary>
    VoidTag = 1,

    /// <summary>An opening tag paired with a matching closing tag on the same range.</summary>
    PairedTag = 2,

    /// <summary>An unpaired or unrecognized raw HTML open or close tag.</summary>
    RawTag = 3,

    /// <summary>An inline image element (<c>&lt;img&gt;</c>) with parsed source and sizing attributes.</summary>
    InlineImage = 4,
}
