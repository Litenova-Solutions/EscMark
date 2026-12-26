using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using EscMark.Wayland.Abstractions.Surface;
using EscMark.Wayland.Abstractions.Windowing;
using EscMark.Wayland.Connection;
using EscMark.Wayland.Interop;

namespace EscMark.Wayland.Input;

/// <summary>
/// Listens to <c>wl_seat</c> capability advertisements and owns the seat's <see cref="WaylandPointer"/> and <see cref="WaylandKeyboard"/>.
/// </summary>
internal sealed unsafe class WaylandSeat : IDisposable
{
    private readonly WaylandGlobals _globals;
    private readonly WaylandEventQueue _events;
    private readonly IPointerWindowHost _windowHost;
    private GCHandle _selfHandle;

    private WaylandPointer? _pointer;
    private WaylandKeyboard? _keyboard;
    private IWindowHitTestClassifier? _hitTestClassifier;
    private SurfaceCursor _requestedCursor = SurfaceCursor.Arrow;
    private bool _disposed;

    public WaylandSeat(WaylandGlobals globals, WaylandEventQueue events, IPointerWindowHost windowHost)
    {
        ArgumentNullException.ThrowIfNull(globals);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(windowHost);

        _globals = globals;
        _events = events;
        _windowHost = windowHost;
        _selfHandle = GCHandle.Alloc(this);

        if (_globals.Seat != 0)
        {
            _ = WaylandBindings.ProxyAddDispatcher(
                _globals.Seat,
                &SeatDispatcher,
                null,
                (void*)GCHandle.ToIntPtr(_selfHandle));
        }
    }

    public uint LastInputSerial
    {
        get
        {
            uint ptrSerial = _pointer?.LastInputSerial ?? 0u;
            uint kbdSerial = _keyboard?.LastInputSerial ?? 0u;
            return Math.Max(ptrSerial, kbdSerial);
        }
    }

    public WindowKeyModifiers CurrentModifiers => _keyboard?.CurrentModifiers ?? WindowKeyModifiers.None;

    public int GetRepeatWaitMs(long nowMs)
        => _keyboard?.GetRepeatWaitMs(nowMs) ?? -1;

    public void FlushRepeats()
        => _keyboard?.FlushRepeats();

    public void SetHitTestClassifier(IWindowHitTestClassifier? classifier)
    {
        _hitTestClassifier = classifier;
        _pointer?.SetHitTestClassifier(classifier);
    }

    public bool SetCursor(SurfaceCursor cursor)
    {
        _requestedCursor = cursor;
        return _pointer?.SetCursor(cursor) ?? false;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _pointer?.Dispose();
        _pointer = null;
        _keyboard?.Dispose();
        _keyboard = null;

        if (_selfHandle.IsAllocated)
        {
            _selfHandle.Free();
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int SeatDispatcher(
        void* implementation,
        void* target,
        uint opcode,
        WaylandBindings.WlMessage* message,
        WaylandBindings.WlArgument* args)
    {
        if (opcode != 0u || target == null || args == null)
        {
            return 0;
        }

        nint userData = WaylandBindings.ProxyGetUserData((nint)target);
        if (userData == 0)
        {
            return 0;
        }

        GCHandle handle = GCHandle.FromIntPtr(userData);
        if (!handle.IsAllocated || handle.Target is not WaylandSeat self || self._disposed)
        {
            return 0;
        }

        self.HandleCapabilities(args[0].U);
        return 0;
    }

    private void HandleCapabilities(uint capabilities)
    {
        if ((capabilities & WaylandProtocolTables.SeatCapabilityPointer) != 0 && _pointer is null)
        {
            _pointer = new WaylandPointer(_globals, _events, _windowHost, () => CurrentModifiers);
            _pointer.SetHitTestClassifier(_hitTestClassifier);
            _pointer.SetCursor(_requestedCursor);
        }

        if ((capabilities & WaylandProtocolTables.SeatCapabilityKeyboard) != 0 && _keyboard is null)
        {
            _keyboard = new WaylandKeyboard(_globals.Seat, _globals.SeatVersion, _events);
        }
    }
}
