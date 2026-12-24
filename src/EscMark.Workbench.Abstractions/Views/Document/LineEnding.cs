namespace EscMark.Workbench.Abstractions.Views.Document;

/// <summary>
/// Line ending sequence preserved when loading and saving a document.
/// </summary>
public enum LineEnding : byte
{
    /// <summary>Unix line feed (<c>\n</c>).</summary>
    LineFeed = 0,

    /// <summary>Windows carriage return plus line feed (<c>\r\n</c>).</summary>
    CarriageReturnLineFeed = 1,
}
