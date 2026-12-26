using EscMark.Wayland.Abstractions.Surface;
using EscMark.Wayland.Abstractions.Windowing;
using EscMark.Wayland.Interop;
using EscMark.Wayland.Raster;
using EscMark.Wayland.Shell;

namespace EscMark.Wayland;

/// <summary>
/// Public factory creating direct Wayland <c>wl_shm</c> desktop windows and headless SIMD offscreen pixel surfaces.
/// </summary>
public sealed class WaylandSurfaceFactory : IWindowSurfaceFactory
{
    private WaylandSurfaceFactory()
    {
    }

    /// <summary>Creates the default <see cref="IWindowSurfaceFactory"/> instance.</summary>
    public static IWindowSurfaceFactory CreateDefault() => new WaylandSurfaceFactory();

    /// <inheritdoc />
    public bool IsWaylandAvailable
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
            {
                return false;
            }

            return WaylandBindings.TryEnsureLoaded();
        }
    }

    /// <inheritdoc />
    public IWindowSurface CreateWaylandWindow(WindowOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new WaylandWindowSurface(options);
    }

    /// <inheritdoc />
    public IWindowSurface CreateOffscreenSurface(int width, int height, float dpiScale = 1.0f)
        => new OffscreenWindowSurface(width, height, dpiScale);
}
