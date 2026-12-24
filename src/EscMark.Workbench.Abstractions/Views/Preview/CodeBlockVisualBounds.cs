using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Settings;

namespace EscMark.Workbench.Abstractions.Views.Preview;

/// <summary>
/// Physical-pixel bounding rectangles for a rendered fenced code block and its horizontal scrollbar.
/// </summary>
public sealed class CodeBlockVisualBounds
{
    /// <summary>Outer frame rectangle of the code block.</summary>
    public required PaneRect BoxRect { get; init; }

    /// <summary>Inner clip rectangle for scrollable code content.</summary>
    public required PaneRect ContentClipRect { get; init; }

    /// <summary>Track rectangle for the horizontal scrollbar.</summary>
    public required PaneRect HorizontalTrackRect { get; init; }

    /// <summary>Thumb rectangle for the horizontal scrollbar.</summary>
    public required PaneRect HorizontalThumbRect { get; init; }
}
