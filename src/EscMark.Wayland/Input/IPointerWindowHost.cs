using EscMark.Wayland.Abstractions.Surface;
using EscMark.Wayland.Abstractions.Windowing;

namespace EscMark.Wayland.Input;

/// <summary>
/// Narrow host boundary allowing <see cref="WaylandPointer"/> to read window scale/size and initiate borderless move or resize requests.
/// </summary>
internal interface IPointerWindowHost
{
    SurfaceSize LogicalSize { get; }

    float DpiScale { get; }

    bool UseNativeFrame { get; }

    void StartInteractiveMove(uint serial);

    void StartInteractiveResize(uint serial, WindowHitRegion region);
}
