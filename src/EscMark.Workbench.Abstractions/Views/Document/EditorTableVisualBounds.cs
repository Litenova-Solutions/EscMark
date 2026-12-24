using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Abstractions.Views.Document;

/// <summary>
/// Computed physical-pixel bounding rectangles for a scrollable Markdown table block inside the raw editor pane.
/// </summary>
public sealed class EditorTableVisualBounds
{
    /// <summary>Outer card rectangle framing the table rows and optional scrollbar footer.</summary>
    public required PaneRect BoxRect { get; init; }

    /// <summary>Clip rectangle for horizontally scrolled table content.</summary>
    public required PaneRect ContentClipRect { get; init; }

    /// <summary>Horizontal scrollbar track rectangle inside the table footer row, or <see cref="PaneRect.Empty"/>.</summary>
    public required PaneRect HorizontalTrackRect { get; init; }

    /// <summary>Draggable horizontal scrollbar thumb rectangle, or <see cref="PaneRect.Empty"/>.</summary>
    public required PaneRect HorizontalThumbRect { get; init; }

    /// <summary>Maximum character column width across the table's logical lines.</summary>
    public required int MaxContentColumns { get; init; }

    /// <summary>Whether the table exceeds the visible content width and needs horizontal scrolling.</summary>
    public required bool NeedsHorizontalScroll { get; init; }
}
