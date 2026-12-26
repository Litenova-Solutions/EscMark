using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Abstractions.Views.Preview;

/// <summary>
/// Physical-pixel layout bounds for a horizontal flowing badge or inline image strip in the preview pane.
/// </summary>
public sealed class ImageStripVisualBounds
{
    /// <summary>Outer bounding rectangle encompassing all wrapped rows in the strip.</summary>
    public required PaneRect StripRect { get; init; }

    /// <summary>Ordered per-item bounds and resolution state for each image or badge in the strip.</summary>
    public required IReadOnlyList<ImageStripItemBounds> Items { get; init; }
}
