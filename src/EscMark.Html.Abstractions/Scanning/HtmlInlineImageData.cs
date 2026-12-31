namespace EscMark.Html.Abstractions.Scanning;

/// <summary>
/// Parsed attributes for an inline HTML image element (<c>&lt;img&gt;</c>).
/// </summary>
public sealed class HtmlInlineImageData
{
    /// <summary>Gets the image source URI or relative path.</summary>
    public required string Source { get; init; }

    /// <summary>Gets the alternative text describing the image.</summary>
    public string AltText { get; init; } = string.Empty;

    /// <summary>Gets the explicit pixel width when specified without a percent suffix, or <see langword="null"/>.</summary>
    public int? WidthPx { get; init; }

    /// <summary>Gets the explicit pixel height when specified, or <see langword="null"/>.</summary>
    public int? HeightPx { get; init; }

    /// <summary>Gets the percentage width when specified with a <c>%</c> suffix, or <see langword="null"/>.</summary>
    public int? WidthPercent { get; init; }
}
