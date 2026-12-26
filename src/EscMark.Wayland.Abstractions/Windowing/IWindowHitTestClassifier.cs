using EscMark.Wayland.Abstractions.Surface;

namespace EscMark.Wayland.Abstractions.Windowing;

/// <summary>
/// Classifies logical pointer coordinates inside a borderless window to initiate compositor move or edge resize actions.
/// </summary>
public interface IWindowHitTestClassifier
{
    /// <summary>
    /// Determines the interactive hit region for <paramref name="logicalPoint"/> within a window of <paramref name="logicalSize"/>.
    /// </summary>
    /// <param name="logicalPoint">Pointer coordinates in logical compositor points.</param>
    /// <param name="logicalSize">Current window dimensions in logical compositor points.</param>
    /// <returns>The classified <see cref="WindowHitRegion"/>.</returns>
    WindowHitRegion Classify(SurfacePoint logicalPoint, SurfaceSize logicalSize);
}
