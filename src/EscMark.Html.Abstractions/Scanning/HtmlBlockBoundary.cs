namespace EscMark.Html.Abstractions.Scanning;

/// <summary>
/// Describes how a detected HTML block should be terminated and whether it tracks balanced multiline container tags.
/// </summary>
/// <param name="EndKind">Line-level termination rule when not tracking balanced container tags.</param>
/// <param name="MultiLineContainerTag">Tag name to balance across blank lines (for example <c>div</c> or <c>table</c>), or <see langword="null"/>.</param>
public readonly record struct HtmlBlockBoundary(HtmlBlockEndKind EndKind, string? MultiLineContainerTag);
