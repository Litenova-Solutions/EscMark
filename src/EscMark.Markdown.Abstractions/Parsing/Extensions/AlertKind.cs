namespace EscMark.Markdown.Abstractions.Parsing.Extensions;

/// <summary>
/// Semantic category for a GitHub-style blockquote alert (<c>[!NOTE]</c>, <c>[!TIP]</c>, <c>[!IMPORTANT]</c>, <c>[!WARNING]</c>, <c>[!CAUTION]</c>).
/// </summary>
public enum AlertKind : byte
{
    /// <summary>Informational note callout.</summary>
    Note = 0,

    /// <summary>Helpful tip or advice callout.</summary>
    Tip = 1,

    /// <summary>Key information required for success.</summary>
    Important = 2,

    /// <summary>Warning requiring user attention to avoid problems.</summary>
    Warning = 3,

    /// <summary>Caution indicating risk of data loss or negative consequences.</summary>
    Caution = 4,
}
