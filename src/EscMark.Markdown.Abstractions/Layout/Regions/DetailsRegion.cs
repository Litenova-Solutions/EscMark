namespace EscMark.Markdown.Abstractions.Layout.Regions;

/// <summary>
/// Locates a collapsible HTML <c>&lt;details&gt;</c> section inside a <see cref="DocumentLayout"/>.
/// </summary>
public sealed class DetailsRegion
{
    /// <summary>Gets the typed zero-based identifier of this details section.</summary>
    public required DetailsSectionId Id { get; init; }

    /// <summary>Gets the zero-based visual line index of the <c>&lt;summary&gt;</c> header line.</summary>
    public required int SummaryLineIndex { get; init; }

    /// <summary>Gets the zero-based visual line index where the collapsible body begins.</summary>
    public required int BodyStartLineIndex { get; init; }

    /// <summary>Gets the exclusive zero-based visual line index where the collapsible body ends.</summary>
    public required int BodyEndLineIndexExclusive { get; init; }

    /// <summary>Gets whether the HTML <c>open</c> attribute was present on the <c>&lt;details&gt;</c> element.</summary>
    public required bool IsInitiallyOpen { get; init; }

    /// <summary>Gets the one-based Markdown source line number where this section begins, or <see langword="null"/>.</summary>
    public int? SourceLineNumber { get; init; }
}
