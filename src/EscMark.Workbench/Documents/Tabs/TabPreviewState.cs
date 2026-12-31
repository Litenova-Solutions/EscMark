using EscMark.Markdown.Abstractions.Layout.Regions;

namespace EscMark.Workbench.Documents.Tabs;

/// <summary>
/// Captures interactive Preview pane toggles and measured diagram dimensions for a single tab session.
/// </summary>
internal sealed class TabPreviewState
{
    /// <summary>Details sections whose expanded/collapsed state has been toggled from their initial state.</summary>
    public required DetailsSectionId[] ToggledDetails { get; init; }

    /// <summary>Diagrams currently showing raw source text instead of rendered graphics.</summary>
    public required DiagramId[] SourceDiagrams { get; init; }

    /// <summary>Cached measured pixel dimensions per diagram identifier.</summary>
    public required KeyValuePair<DiagramId, (int WidthPx, int HeightPx)>[] DiagramSizes { get; init; }
}
