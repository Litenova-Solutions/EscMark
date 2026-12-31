using EscMark.Markdown.Abstractions.Parsing.Extensions;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Abstractions.Views.Preview;

/// <summary>
/// Physical-pixel bounding rectangles and state for a rendered diagram or display math block in Preview.
/// </summary>
public sealed class DiagramVisualBounds
{
    /// <summary>Outer framed card rectangle for the diagram block.</summary>
    public required PaneRect BoxRect { get; init; }

    /// <summary>Inner rectangle where the rendered diagram graphic is painted.</summary>
    public required PaneRect DiagramRect { get; init; }

    /// <summary>Bounding rectangle of the button toggling between rendered diagram and raw source.</summary>
    public required PaneRect ToggleSourceButtonRect { get; init; }

    /// <summary>Whether the raw diagram source is currently displayed instead of the rendered graphic.</summary>
    public required bool ShowingSource { get; init; }

    /// <summary>Kind of diagram or math block.</summary>
    public required DiagramBlockKind Kind { get; init; }

    /// <summary>Raw unformatted source text of the diagram or formula.</summary>
    public required string RawSource { get; init; }

    /// <summary>Rendered diagram width in physical pixels.</summary>
    public required int WidthPx { get; init; }

    /// <summary>Rendered diagram height in physical pixels.</summary>
    public required int HeightPx { get; init; }
}
