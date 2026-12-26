using EscMark.Wayland.Abstractions.Surface;

namespace EscMark.Wayland.Abstractions.Windowing;

/// <summary>
/// Public entry point for creating Wayland desktop windows and offscreen SIMD pixel surfaces.
/// </summary>
public interface IWindowSurfaceFactory
{
    /// <summary>
    /// Gets whether a live Wayland compositor session (<c>WAYLAND_DISPLAY</c>) and <c>libwayland-client.so.0</c> are available.
    /// </summary>
    bool IsWaylandAvailable { get; }

    /// <summary>
    /// Connects to the active Wayland compositor, creates an <c>xdg_toplevel</c> window backed by double-buffered <c>wl_shm</c>,
    /// waits for the initial compositor configure sequence, and returns the ready window surface.
    /// </summary>
    /// <param name="options">Initial window title, app ID, dimensions, and chrome options.</param>
    /// <returns>Connected Wayland window surface.</returns>
    IWindowSurface CreateWaylandWindow(WindowOptions options);

    /// <summary>
    /// Creates an in-memory offscreen <see cref="IWindowSurface"/> backed by the SIMD BGRA8888 software compositor.
    /// Requires no display server and is suitable for headless rendering and visual tests.
    /// </summary>
    /// <param name="width">Surface width in physical pixels.</param>
    /// <param name="height">Surface height in physical pixels.</param>
    /// <param name="dpiScale">Logical-to-physical DPI scale factor reported by the surface.</param>
    /// <returns>Offscreen pixel surface.</returns>
    IWindowSurface CreateOffscreenSurface(int width, int height, float dpiScale = 1.0f);
}
