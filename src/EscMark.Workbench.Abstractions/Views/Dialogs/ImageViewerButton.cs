namespace EscMark.Workbench.Abstractions.Views.Dialogs;

/// <summary>
/// Interactive toolbar buttons displayed inside the preview Image Viewer modal overlay.
/// </summary>
public enum ImageViewerButton : byte
{
    /// <summary>Step to the previous local image in the document.</summary>
    Previous,

    /// <summary>Step to the next local image in the document.</summary>
    Next,

    /// <summary>Decrease image zoom magnification.</summary>
    ZoomOut,

    /// <summary>Increase image zoom magnification.</summary>
    ZoomIn,

    /// <summary>Fit the entire image inside the viewer canvas and reset pan.</summary>
    Fit,

    /// <summary>Display the image at 100% actual pixel size (1:1).</summary>
    ActualSize,

    /// <summary>Open the hyperlink target wrapping this image, when present.</summary>
    OpenLink,

    /// <summary>Close the Image Viewer overlay.</summary>
    Close,
}
