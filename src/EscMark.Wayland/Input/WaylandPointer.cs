using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using EscMark.Wayland.Abstractions.Surface;
using EscMark.Wayland.Abstractions.Windowing;
using EscMark.Wayland.Connection;
using EscMark.Wayland.Interop;

namespace EscMark.Wayland.Input;

/// <summary>
/// Owns the <c>wl_pointer</c> proxy and <see cref="WaylandCursorController"/>, handling motion, multi-click detection, high-resolution scroll accumulation, and borderless move/resize initiation.
/// </summary>
internal sealed unsafe class WaylandPointer : IDisposable
{
    private readonly WaylandEventQueue _events;
    private readonly IPointerWindowHost _windowHost;
    private readonly Func<WindowKeyModifiers> _getModifiers;
    private readonly uint _seatVersion;
    private readonly WaylandCursorController? _cursorController;
    private GCHandle _selfHandle;
    private nint _pointerProxy;

    private IWindowHitTestClassifier? _hitTestClassifier;
    private SurfaceCursor _requestedCursor = SurfaceCursor.Arrow;
    private double _logicalX;
    private double _logicalY;
    private bool _primaryButtonHeld;
    private long _lastClickMs;
    private int _lastClickX;
    private int _lastClickY;
    private PointerButton _lastClickButton;
    private int _clickCount;

    private bool _hasPendingScrollV120;
    private bool _hasPendingScrollH120;
    private int _pendingScrollV120;
    private int _pendingScrollH120;
    private float _pendingScrollV;
    private float _pendingScrollH;
    private bool _disposed;

    public WaylandPointer(
        WaylandGlobals globals,
        WaylandEventQueue events,
        IPointerWindowHost windowHost,
        Func<WindowKeyModifiers> getModifiers)
    {
        ArgumentNullException.ThrowIfNull(globals);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(windowHost);
        ArgumentNullException.ThrowIfNull(getModifiers);

        _events = events;
        _windowHost = windowHost;
        _getModifiers = getModifiers;
        _seatVersion = globals.SeatVersion;
        _selfHandle = GCHandle.Alloc(this);

        Span<WaylandBindings.WlArgument> args = stackalloc WaylandBindings.WlArgument[1];
        args[0].O = 0;
        _pointerProxy = WaylandBindings.MarshalArgs(globals.Seat, 0u, WaylandProtocolTables.Instance.WlPointer, _seatVersion, 0u, args);
        if (_pointerProxy != 0)
        {
            _ = WaylandBindings.ProxyAddDispatcher(
                _pointerProxy,
                &PointerDispatcher,
                null,
                (void*)GCHandle.ToIntPtr(_selfHandle));
            _cursorController = new WaylandCursorController(globals.Compositor, globals.Shm, globals.CursorShapeManager, _pointerProxy);
        }
    }

    public uint LastInputSerial { get; private set; }

    public void SetHitTestClassifier(IWindowHitTestClassifier? classifier)
        => _hitTestClassifier = classifier;

    public bool SetCursor(SurfaceCursor cursor)
    {
        _requestedCursor = cursor;
        return !_disposed && (_cursorController?.SetCursor(cursor) ?? false);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _cursorController?.Dispose();
        Utf8Marshaler.DestroyProxy(ref _pointerProxy, releaseOpcode: 1u, hasDestructor: _seatVersion >= 3u);
        if (_selfHandle.IsAllocated)
        {
            _selfHandle.Free();
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int PointerDispatcher(
        void* implementation,
        void* target,
        uint opcode,
        WaylandBindings.WlMessage* message,
        WaylandBindings.WlArgument* args)
    {
        if (target == null || args == null)
        {
            return 0;
        }

        nint userData = WaylandBindings.ProxyGetUserData((nint)target);
        if (userData == 0)
        {
            return 0;
        }

        GCHandle handle = GCHandle.FromIntPtr(userData);
        if (!handle.IsAllocated || handle.Target is not WaylandPointer self || self._disposed)
        {
            return 0;
        }

        self.HandleEvent(opcode, args);
        return 0;
    }

    private void HandleEvent(uint opcode, WaylandBindings.WlArgument* args)
    {
        switch (opcode)
        {
            case 0u: // enter(serial, surface, sx, sy)
                uint enterSerial = args[0].U;
                LastInputSerial = enterSerial;
                _logicalX = WaylandBindings.FixedToDouble(args[2].F);
                _logicalY = WaylandBindings.FixedToDouble(args[3].F);
                _cursorController?.OnPointerEnter(enterSerial, _windowHost.DpiScale);
                _cursorController?.SetCursor(_requestedCursor);
                break;

            case 1u: // leave
                _primaryButtonHeld = false;
                break;

            case 2u: // motion(time, sx, sy)
                _logicalX = WaylandBindings.FixedToDouble(args[1].F);
                _logicalY = WaylandBindings.FixedToDouble(args[2].F);
                _events.Enqueue(new WindowEvent.PointerMove
                {
                    X = ScaleToPhysical(_logicalX),
                    Y = ScaleToPhysical(_logicalY),
                    PrimaryButtonHeld = _primaryButtonHeld,
                });
                break;

            case 3u: // button(serial, time, button, state)
                HandleButton(args[0].U, args[2].U, args[3].U);
                break;

            case 4u: // axis(time, axis, value)
                double val = WaylandBindings.FixedToDouble(args[2].F);
                if (args[1].U == WaylandProtocolTables.AxisVerticalScroll)
                {
                    _pendingScrollV += (float)(-val / 15.0);
                }
                else if (args[1].U == WaylandProtocolTables.AxisHorizontalScroll)
                {
                    _pendingScrollH += (float)(val / 15.0);
                }

                if (_seatVersion < 5u)
                {
                    FlushPendingScroll();
                }

                break;

            case 5u: // frame
                FlushPendingScroll();
                break;

            case 9u: // axis_value120(axis, value120)
                if (args[0].U == WaylandProtocolTables.AxisVerticalScroll)
                {
                    _hasPendingScrollV120 = true;
                    _pendingScrollV120 += -args[1].I;
                }
                else if (args[0].U == WaylandProtocolTables.AxisHorizontalScroll)
                {
                    _hasPendingScrollH120 = true;
                    _pendingScrollH120 += args[1].I;
                }

                break;
        }
    }

    private void HandleButton(uint serial, uint linuxButton, uint state)
    {
        LastInputSerial = serial;
        if (!TryMapButton(linuxButton, out PointerButton button))
        {
            return;
        }

        int physX = ScaleToPhysical(_logicalX);
        int physY = ScaleToPhysical(_logicalY);
        bool pressed = state == WaylandProtocolTables.ButtonStatePressed;

        if (button == PointerButton.Primary && pressed && !_windowHost.UseNativeFrame && _hitTestClassifier is { } classifier)
        {
            SurfacePoint logicalPoint = new((int)Math.Round(_logicalX), (int)Math.Round(_logicalY));
            WindowHitRegion region = classifier.Classify(logicalPoint, _windowHost.LogicalSize);
            if (region == WindowHitRegion.Draggable)
            {
                _windowHost.StartInteractiveMove(serial);
                return;
            }

            if (region != WindowHitRegion.Normal)
            {
                _windowHost.StartInteractiveResize(serial, region);
                return;
            }
        }

        if (button == PointerButton.Primary)
        {
            _primaryButtonHeld = pressed;
        }

        if (pressed)
        {
            long nowMs = Environment.TickCount64;
            if (button == _lastClickButton
                && nowMs - _lastClickMs <= 400
                && Math.Abs(physX - _lastClickX) <= 6
                && Math.Abs(physY - _lastClickY) <= 6)
            {
                _clickCount = Math.Min(3, _clickCount + 1);
            }
            else
            {
                _clickCount = 1;
            }

            _lastClickMs = nowMs;
            _lastClickX = physX;
            _lastClickY = physY;
            _lastClickButton = button;

            _events.Enqueue(new WindowEvent.PointerButtonDown
            {
                X = physX,
                Y = physY,
                Button = button,
                ClickCount = _clickCount,
                Modifiers = _getModifiers(),
            });
        }
        else
        {
            _events.Enqueue(new WindowEvent.PointerButtonUp
            {
                X = physX,
                Y = physY,
                Button = button,
            });
        }
    }

    private void FlushPendingScroll()
    {
        float dy = _hasPendingScrollV120 ? _pendingScrollV120 / 120.0f : _pendingScrollV;
        float dx = _hasPendingScrollH120 ? _pendingScrollH120 / 120.0f : _pendingScrollH;

        _hasPendingScrollV120 = false;
        _hasPendingScrollH120 = false;
        _pendingScrollV120 = 0;
        _pendingScrollH120 = 0;
        _pendingScrollV = 0f;
        _pendingScrollH = 0f;

        if (MathF.Abs(dy) < 0.001f && MathF.Abs(dx) < 0.001f)
        {
            return;
        }

        _events.Enqueue(new WindowEvent.PointerWheel
        {
            X = ScaleToPhysical(_logicalX),
            Y = ScaleToPhysical(_logicalY),
            DeltaY = dy,
            DeltaX = dx,
            Modifiers = _getModifiers(),
        });
    }

    private int ScaleToPhysical(double logicalCoord)
        => (int)MathF.Round((float)(logicalCoord * _windowHost.DpiScale));

    private static bool TryMapButton(uint linuxButton, out PointerButton button)
    {
        switch (linuxButton)
        {
            case WaylandProtocolTables.BtnLeft:
                button = PointerButton.Primary;
                return true;
            case WaylandProtocolTables.BtnMiddle:
                button = PointerButton.Middle;
                return true;
            case WaylandProtocolTables.BtnRight:
                button = PointerButton.Secondary;
                return true;
            case WaylandProtocolTables.BtnSide:
                button = PointerButton.Back;
                return true;
            case WaylandProtocolTables.BtnExtra:
                button = PointerButton.Forward;
                return true;
            default:
                button = default;
                return false;
        }
    }
}
