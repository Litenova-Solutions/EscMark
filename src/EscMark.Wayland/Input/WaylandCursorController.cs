using EscMark.Wayland.Abstractions.Surface;
using EscMark.Wayland.Interop;

namespace EscMark.Wayland.Input;

/// <summary>
/// Applies pointer cursor shapes through <c>wp_cursor_shape_device_v1</c> when available, with a <c>libwayland-cursor</c> theme fallback.
/// </summary>
internal sealed unsafe class WaylandCursorController : IDisposable
{
    private static readonly string[] ArrowCursorNames = ["left_ptr", "default"];
    private static readonly string[] IBeamCursorNames = ["xterm", "text"];
    private static readonly string[] HandCursorNames = ["hand2", "pointer"];
    private static readonly string[] ResizeHorizontalCursorNames = ["ew-resize", "sb_h_double_arrow"];
    private static readonly string[] ResizeVerticalCursorNames = ["ns-resize", "sb_v_double_arrow"];
    private static readonly string[] ResizeTopLeftBottomRightCursorNames = ["nwse-resize"];
    private static readonly string[] ResizeTopRightBottomLeftCursorNames = ["nesw-resize"];

    private readonly nint _compositor;
    private readonly nint _shm;
    private readonly nint _cursorShapeManager;
    private readonly nint _pointer;

    private nint _shapeDevice;
    private nint _cursorTheme;
    private int _cursorThemeSize;
    private nint _cursorSurface;
    private SurfaceCursor _currentCursor = SurfaceCursor.Arrow;
    private uint _lastEnterSerial;
    private uint _appliedForSerial;
    private float _dpiScale = 1.0f;
    private bool _disposed;

    public WaylandCursorController(nint compositor, nint shm, nint cursorShapeManager, nint pointer)
    {
        _compositor = compositor;
        _shm = shm;
        _cursorShapeManager = cursorShapeManager;
        _pointer = pointer;
    }

    public void OnPointerEnter(uint serial, float dpiScale)
    {
        _lastEnterSerial = serial;
        if (dpiScale > 0.1f && dpiScale != _dpiScale)
        {
            _dpiScale = dpiScale;
            _appliedForSerial = 0;
        }

        if (!_disposed)
        {
            SetCursor(_currentCursor);
        }
    }

    public bool SetCursor(SurfaceCursor cursor)
    {
        if (_disposed)
        {
            return false;
        }

        if (cursor == _currentCursor && _appliedForSerial == _lastEnterSerial)
        {
            return false;
        }

        _currentCursor = cursor;
        if (_lastEnterSerial == 0 || _pointer == 0)
        {
            return false;
        }

        EnsureShapeDevice();
        if (_shapeDevice != 0)
        {
            Span<WaylandBindings.WlArgument> args = stackalloc WaylandBindings.WlArgument[2];
            args[0].U = _lastEnterSerial;
            args[1].U = MapShape(cursor);
            WaylandBindings.MarshalArgs(_shapeDevice, 1, null, WaylandBindings.ProxyGetVersion(_shapeDevice), 0, args);
            _appliedForSerial = _lastEnterSerial;
            return true;
        }

        if (ApplyFallbackCursor(cursor))
        {
            _appliedForSerial = _lastEnterSerial;
            return true;
        }

        return false;
    }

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

    private bool ApplyFallbackCursor(SurfaceCursor cursor)
    {
        if (_compositor == 0 || _shm == 0 || !WaylandCursorBindings.TryEnsureLoaded())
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

        Span<WaylandBindings.WlArgument> attachArgs = stackalloc WaylandBindings.WlArgument[3];
        attachArgs[0].O = buffer;
        attachArgs[1].I = 0;
        attachArgs[2].I = 0;
        WaylandBindings.MarshalArgs(_cursorSurface, 1, null, WaylandBindings.ProxyGetVersion(_cursorSurface), 0, attachArgs);
        WaylandBindings.MarshalVoid(_cursorSurface, 6, 0);

        Span<WaylandBindings.WlArgument> setCursorArgs = stackalloc WaylandBindings.WlArgument[4];
        setCursorArgs[0].U = _lastEnterSerial;
        setCursorArgs[1].O = _cursorSurface;
        setCursorArgs[2].I = (int)image->HotspotX;
        setCursorArgs[3].I = (int)image->HotspotY;
        WaylandBindings.MarshalArgs(_pointer, 0, null, WaylandBindings.ProxyGetVersion(_pointer), 0, setCursorArgs);
        return true;
    }

    private static uint MapShape(SurfaceCursor cursor) => cursor switch
    {
        SurfaceCursor.Hand => WaylandProtocolTables.CursorShapePointer,
        SurfaceCursor.IBeam => WaylandProtocolTables.CursorShapeText,
        SurfaceCursor.ResizeHorizontal => WaylandProtocolTables.CursorShapeEwResize,
        SurfaceCursor.ResizeVertical => WaylandProtocolTables.CursorShapeNsResize,
        SurfaceCursor.ResizeTopRightBottomLeft => WaylandProtocolTables.CursorShapeNeswResize,
        SurfaceCursor.ResizeTopLeftBottomRight => WaylandProtocolTables.CursorShapeNwseResize,
        _ => WaylandProtocolTables.CursorShapeDefault,
    };

    private static string[] GetFallbackNames(SurfaceCursor cursor) => cursor switch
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
