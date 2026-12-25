using LiteWayland.Abstractions.Surface;
using LiteWayland.Interop;

namespace LiteWayland.Wayland;

/// <summary>
/// Applies pointer cursor shapes through a
/// <c>wp_cursor_shape_device_v1</c> when available, with a
/// <c>libwayland-cursor</c> theme fallback on the primary pointer.
/// </summary>
internal sealed unsafe class WaylandCursorController : IDisposable
{
    private static readonly string[] ArrowCursorNames = new[] { "left_ptr", "default" };
    private static readonly string[] IBeamCursorNames = new[] { "xterm", "text" };
    private static readonly string[] HandCursorNames = new[] { "hand2", "pointer" };
    private static readonly string[] ResizeHorizontalCursorNames = new[] { "ew-resize", "sb_h_double_arrow" };
    private static readonly string[] ResizeVerticalCursorNames = new[] { "ns-resize", "sb_v_double_arrow" };
    private static readonly string[] ResizeTopLeftBottomRightCursorNames = new[] { "nwse-resize" };
    private static readonly string[] ResizeTopRightBottomLeftCursorNames = new[] { "nesw-resize" };

    private readonly nint _compositor;
    private readonly nint _shm;
    private readonly nint _cursorShapeManager;
    private readonly nint _pointer;

    private nint _shapeDevice;
    private nint _cursorTheme;
    private int _cursorThemeSize;
    private nint _cursorSurface;
    private SurfaceCursor _currentCursor;
    private uint _lastEnterSerial;
    private uint _appliedForSerial;
    private float _dpiScale = 1.0f;
    private bool _disposed;

    /// <summary>Creates a cursor controller for the given pointer.</summary>
    /// <param name="compositor">The <c>wl_compositor</c> proxy used for the fallback cursor surface, or zero.</param>
    /// <param name="shm">The <c>wl_shm</c> proxy used by the fallback cursor theme, or zero.</param>
    /// <param name="cursorShapeManager">The <c>wp_cursor_shape_manager_v1</c> proxy, or zero when unavailable.</param>
    /// <param name="pointer">The <c>wl_pointer</c> proxy whose cursor is controlled.</param>
    public WaylandCursorController(nint compositor, nint shm, nint cursorShapeManager, nint pointer)
    {
        _compositor = compositor;
        _shm = shm;
        _cursorShapeManager = cursorShapeManager;
        _pointer = pointer;
        _currentCursor = SurfaceCursor.Arrow;
    }

    /// <summary>
    /// Records a pointer enter serial and scale, then re-applies the current
    /// cursor against the new serial.
    /// </summary>
    /// <param name="serial">Serial from the pointer enter event.</param>
    /// <param name="dpiScale">Logical-to-physical scale for fallback cursor sizing.</param>
    public void OnPointerEnter(uint serial, float dpiScale)
    {
        _lastEnterSerial = serial;
        if (dpiScale > 0.1f && dpiScale != _dpiScale)
        {
            _dpiScale = dpiScale;
            _appliedForSerial = 0;
        }

        if (_disposed == false)
        {
            SetCursor(_currentCursor);
        }
    }

    /// <summary>
    /// Sets the desired cursor shape. Repeated calls with the current shape
    /// for the current enter serial return immediately.
    /// </summary>
    /// <param name="cursor">Desired cursor shape.</param>
    public void SetCursor(SurfaceCursor cursor)
    {
        if (_disposed)
        {
            return;
        }

        if (cursor == _currentCursor && _appliedForSerial == _lastEnterSerial)
        {
            return;
        }

        _currentCursor = cursor;

        if (_lastEnterSerial == 0 || _pointer == 0)
        {
            return;
        }

        EnsureShapeDevice();
        if (_shapeDevice != 0)
        {
            uint shape = MapShape(cursor);
            WaylandBindings.WlArgument[] args = new WaylandBindings.WlArgument[2];
            args[0].U = _lastEnterSerial;
            args[1].U = shape;
            WaylandBindings.MarshalArgs(_shapeDevice, 1, null, WaylandBindings.ProxyGetVersion(_shapeDevice), 0, args);
            _appliedForSerial = _lastEnterSerial;
            return;
        }

        if (ApplyFallbackCursor(cursor))
        {
            _appliedForSerial = _lastEnterSerial;
        }
    }

    /// <summary>Destroys the cursor shape device, fallback cursor surface, and fallback cursor theme.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        GC.SuppressFinalize(this);

        if (_shapeDevice != 0)
        {
            WaylandBindings.MarshalVoid(_shapeDevice, 0, WaylandBindings.MarshalFlagDestroy);
            _shapeDevice = 0;
        }

        if (_cursorSurface != 0)
        {
            WaylandBindings.MarshalVoid(_cursorSurface, 0, WaylandBindings.MarshalFlagDestroy);
            _cursorSurface = 0;
        }

        if (_cursorTheme != 0)
        {
            WaylandCursorBindings.ThemeDestroy(_cursorTheme);
            _cursorTheme = 0;
            _cursorThemeSize = 0;
        }

        _lastEnterSerial = 0;
        _appliedForSerial = 0;
    }

    /// <summary>Creates the cursor shape device on first use when the manager and pointer are present.</summary>
    private void EnsureShapeDevice()
    {
        if (_shapeDevice != 0 || _cursorShapeManager == 0 || _pointer == 0)
        {
            return;
        }

        Span<WaylandBindings.WlArgument> args = stackalloc WaylandBindings.WlArgument[2];
        args[0].O = 0;
        args[1].O = _pointer;
        _shapeDevice = WaylandBindings.MarshalArgs(
            _cursorShapeManager,
            1,
            WaylandProtocolTables.Instance.WpCursorShapeDeviceV1,
            WaylandBindings.ProxyGetVersion(_cursorShapeManager),
            0,
            args);
    }

    /// <summary>Applies a cursor through the libwayland-cursor theme fallback.</summary>
    /// <param name="cursor">Desired cursor shape.</param>
    /// <returns>True when the fallback cursor was set on the pointer.</returns>
    private bool ApplyFallbackCursor(SurfaceCursor cursor)
    {
        if (_compositor == 0 || _shm == 0 || WaylandCursorBindings.TryEnsureLoaded() == false)
        {
            return false;
        }

        int scaleInt = Math.Max(1, (int)MathF.Round(_dpiScale));
        int themeSize = 24 * scaleInt;
        if (_cursorTheme == 0 || _cursorThemeSize != themeSize)
        {
            if (_cursorTheme != 0)
            {
                WaylandCursorBindings.ThemeDestroy(_cursorTheme);
                _cursorTheme = 0;
                _cursorThemeSize = 0;
            }

            if (_cursorSurface != 0)
            {
                WaylandBindings.MarshalVoid(_cursorSurface, 0, WaylandBindings.MarshalFlagDestroy);
                _cursorSurface = 0;
            }

            _cursorTheme = WaylandCursorBindings.ThemeLoad(null, themeSize, _shm);
            _cursorThemeSize = themeSize;
            if (_cursorTheme == 0)
            {
                return false;
            }
        }

        if (_cursorSurface == 0)
        {
            Span<WaylandBindings.WlArgument> surfArgs = stackalloc WaylandBindings.WlArgument[1];
            surfArgs[0].O = 0;
            _cursorSurface = WaylandBindings.MarshalArgs(
                _compositor,
                0,
                WaylandProtocolTables.Instance.WlSurface,
                WaylandBindings.ProxyGetVersion(_compositor),
                0,
                surfArgs);
            if (_cursorSurface == 0)
            {
                return false;
            }
        }

        WaylandCursorBindings.WlCursor* wlCursor = null;
        foreach (string name in GetFallbackNames(cursor))
        {
            wlCursor = WaylandCursorBindings.ThemeGetCursor(_cursorTheme, name);
            if (wlCursor != null)
            {
                break;
            }
        }

        if (wlCursor == null || wlCursor->ImageCount == 0 || wlCursor->Images == null)
        {
            return false;
        }

        WaylandCursorBindings.WlCursorImage* image = wlCursor->Images[0];
        if (image == null)
        {
            return false;
        }

        nint buffer = WaylandCursorBindings.ImageGetBuffer(image);
        if (buffer == 0)
        {
            return false;
        }

        int hotspotX = (int)image->HotspotX;
        int hotspotY = (int)image->HotspotY;

        WaylandBindings.WlArgument[] attachArgs = new WaylandBindings.WlArgument[3];
        attachArgs[0].O = buffer;
        attachArgs[1].I = 0;
        attachArgs[2].I = 0;
        WaylandBindings.MarshalArgs(_cursorSurface, 1, null, WaylandBindings.ProxyGetVersion(_cursorSurface), 0, attachArgs);

        WaylandBindings.MarshalVoid(_cursorSurface, 6, 0);

        WaylandBindings.WlArgument[] setCursorArgs = new WaylandBindings.WlArgument[4];
        setCursorArgs[0].U = _lastEnterSerial;
        setCursorArgs[1].O = _cursorSurface;
        setCursorArgs[2].I = hotspotX;
        setCursorArgs[3].I = hotspotY;
        WaylandBindings.MarshalArgs(_pointer, 0, null, WaylandBindings.ProxyGetVersion(_pointer), 0, setCursorArgs);
        return true;
    }

    /// <summary>Maps a surface cursor to a <c>wp_cursor_shape_device_v1</c> shape value.</summary>
    /// <param name="cursor">Desired cursor shape.</param>
    /// <returns>Protocol shape value.</returns>
    private static uint MapShape(SurfaceCursor cursor)
        => cursor switch
        {
            SurfaceCursor.Hand => WaylandProtocolTables.CursorShapePointer,
            SurfaceCursor.IBeam => WaylandProtocolTables.CursorShapeText,
            SurfaceCursor.ResizeHorizontal => WaylandProtocolTables.CursorShapeEwResize,
            SurfaceCursor.ResizeVertical => WaylandProtocolTables.CursorShapeNsResize,
            SurfaceCursor.ResizeTopRightBottomLeft => WaylandProtocolTables.CursorShapeNeswResize,
            SurfaceCursor.ResizeTopLeftBottomRight => WaylandProtocolTables.CursorShapeNwseResize,
            _ => WaylandProtocolTables.CursorShapeDefault,
        };

    /// <summary>Lists fallback theme cursor names in lookup order for a surface cursor.</summary>
    /// <param name="cursor">Desired cursor shape.</param>
    /// <returns>Theme cursor names to try in order.</returns>
    private static string[] GetFallbackNames(SurfaceCursor cursor)
        => cursor switch
        {
            SurfaceCursor.IBeam => IBeamCursorNames,
            SurfaceCursor.Hand => HandCursorNames,
            SurfaceCursor.ResizeHorizontal => ResizeHorizontalCursorNames,
            SurfaceCursor.ResizeVertical => ResizeVerticalCursorNames,
            SurfaceCursor.ResizeTopLeftBottomRight => ResizeTopLeftBottomRightCursorNames,
            SurfaceCursor.ResizeTopRightBottomLeft => ResizeTopRightBottomLeftCursorNames,
            _ => ArrowCursorNames,
        };
}
