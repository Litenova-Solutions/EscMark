namespace EscMark.Html.Abstractions.Scanning;

/// <summary>
/// Termination rule for a CommonMark HTML block.
/// </summary>
public enum HtmlBlockEndKind : byte
{
    /// <summary>Block terminates at the next blank line.</summary>
    BlankLine = 0,

    /// <summary>Block terminates on a line containing <c>--&gt;</c>.</summary>
    CommentClose = 1,

    /// <summary>Block terminates on a line containing <c>?&gt;</c>.</summary>
    ProcessingClose = 2,

    /// <summary>Block terminates on a line containing <c>]]&gt;</c>.</summary>
    CDataClose = 3,

    /// <summary>Block terminates on a line containing <c>&gt;</c>.</summary>
    AngleClose = 4,
}
