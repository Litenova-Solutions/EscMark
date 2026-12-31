using EscMark.Markdown.Abstractions.Layout;
using EscMark.Workbench.Abstractions.Platform;

namespace EscMark.Workbench.Panes.Preview;

/// <summary>
/// Resolved local image entry within the active Markdown preview, used for click hit-testing and lightbox navigation.
/// </summary>
internal readonly record struct PreviewLocalImage(
    ImageRegion Region,
    string LocalPath,
    ImageDimensions IntrinsicSize);
