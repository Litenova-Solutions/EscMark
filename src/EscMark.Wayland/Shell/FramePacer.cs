using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using EscMark.Wayland.Abstractions.Surface;
using EscMark.Wayland.Abstractions.Windowing;
using EscMark.Wayland.Connection;
using EscMark.Wayland.Interop;
using EscMark.Wayland.Raster;

namespace EscMark.Wayland.Shell;

/// <summary>
/// Coordinates <see cref="ShmBufferPool"/> slot acquisition, <c>wl_surface.frame</c> VSync pacing callbacks, and damage commits.
/// </summary>
internal sealed unsafe class FramePacer : IDisposable
{
    private readonly WaylandConnection _connection;
    private readonly WaylandGlobals _globals;
    private readonly WaylandProtocolTables _tables;
    private readonly WaylandEventQueue _events;
    private readonly SimdFramebufferCanvas _canvas;
    private readonly nint _surface;
    private readonly ShmBufferPool _shmPool;
    private GCHandle _selfHandle;

    private nint _currentWlBuffer;
    private nint _frameCallback;
    private SurfaceSize _physicalSize;
    private bool _framePrepared;
    private bool _disposed;

    public FramePacer(
        WaylandConnection connection,
        WaylandGlobals globals,
        WaylandProtocolTables tables,
        WaylandEventQueue events,
        SimdFramebufferCanvas canvas,
        nint surface)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(globals);
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(canvas);

        _connection = connection;
        _globals = globals;
        _tables = tables;
        _events = events;
        _canvas = canvas;
        _surface = surface;
        _shmPool = new ShmBufferPool(globals.Shm);
        _selfHandle = GCHandle.Alloc(this);
    }

    public SurfaceSize PhysicalSize => _physicalSize;

    public bool IsFramePending => _frameCallback != 0;

    public void Reallocate(SurfaceSize physicalSize)
    {
        if (_disposed)
        {
            return;
        }

        Utf8Marshaler.DestroyProxy(ref _frameCallback, releaseOpcode: 0u, hasDestructor: false);
        _physicalSize = physicalSize;
        _shmPool.EnsureSize(physicalSize.Width, physicalSize.Height);
        _framePrepared = false;
        _currentWlBuffer = 0;
        _ = TryAcquireAndBind();
    }

    public void PrepareFrame()
    {
        if (_disposed)
        {
            return;
        }

        if (_framePrepared && _currentWlBuffer != 0)
        {
            return;
        }

        _connection.DispatchPending();
        if (TryAcquireAndBind())
        {
            return;
        }

        // All 4 pool slots are still held by the compositor: wait briefly for wl_buffer.release.
        long deadlineMs = Environment.TickCount64 + 100;
        while (!_disposed && Environment.TickCount64 < deadlineMs)
        {
            _connection.PollDisplayOnce(timeoutMs: 8);
            if (TryAcquireAndBind())
            {
                return;
            }
        }
    }

    public void CommitFrame(SurfaceSize logicalSize, Action applyViewportOrScale)
    {
        if (_disposed || _surface == 0 || !_framePrepared || _currentWlBuffer == 0)
        {
            return;
        }

        nint buffer = _currentWlBuffer;
        SurfaceRect damage = _canvas.ConsumeDamageRect();
        if (damage.IsEmpty)
        {
            damage = new SurfaceRect(0, 0, _physicalSize.Width, _physicalSize.Height);
        }

        applyViewportOrScale();

        if (_frameCallback == 0)
        {
            Span<WaylandBindings.WlArgument> frameArgs = stackalloc WaylandBindings.WlArgument[1];
            frameArgs[0].O = 0;
            _frameCallback = WaylandBindings.MarshalArgs(_surface, 3u, _tables.WlCallback, 1u, 0u, frameArgs);
            if (_frameCallback != 0)
            {
                _ = WaylandBindings.ProxyAddDispatcher(
                    _frameCallback,
                    &FrameCallbackDispatcher,
                    null,
                    (void*)GCHandle.ToIntPtr(_selfHandle));
            }
        }

        Span<WaylandBindings.WlArgument> attachArgs = stackalloc WaylandBindings.WlArgument[3];
        attachArgs[0].O = buffer;
        attachArgs[1].I = 0;
        attachArgs[2].I = 0;
        WaylandBindings.MarshalArgs(_surface, 1u, null, WaylandBindings.ProxyGetVersion(_surface), 0u, attachArgs);

        Span<WaylandBindings.WlArgument> dmgArgs = stackalloc WaylandBindings.WlArgument[4];
        if (_globals.CompositorVersion >= 4u)
        {
            dmgArgs[0].I = damage.X;
            dmgArgs[1].I = damage.Y;
            dmgArgs[2].I = damage.Width;
            dmgArgs[3].I = damage.Height;
            WaylandBindings.MarshalArgs(_surface, 9u, null, WaylandBindings.ProxyGetVersion(_surface), 0u, dmgArgs);
        }
        else
        {
            dmgArgs[0].I = 0;
            dmgArgs[1].I = 0;
            dmgArgs[2].I = logicalSize.Width;
            dmgArgs[3].I = logicalSize.Height;
            WaylandBindings.MarshalArgs(_surface, 2u, null, WaylandBindings.ProxyGetVersion(_surface), 0u, dmgArgs);
        }

        WaylandBindings.MarshalVoid(_surface, 6u);
        _shmPool.MarkCurrentBusy();
        _framePrepared = false;
        _currentWlBuffer = 0;
        _connection.Flush();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Utf8Marshaler.DestroyProxy(ref _frameCallback, releaseOpcode: 0u, hasDestructor: false);
        _shmPool.Dispose();
        if (_selfHandle.IsAllocated)
        {
            _selfHandle.Free();
        }
    }

    private bool TryAcquireAndBind()
    {
        if (_shmPool.TryAcquireFreeBackBuffer(out nint wlBuffer, out uint* pixels, out int stride))
        {
            _currentWlBuffer = wlBuffer;
            _framePrepared = true;
            _canvas.BindUnmanagedBuffer(pixels, _physicalSize.Width, _physicalSize.Height, stride);
            return true;
        }

        return false;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int FrameCallbackDispatcher(
        void* implementation,
        void* target,
        uint opcode,
        WaylandBindings.WlMessage* message,
        WaylandBindings.WlArgument* args)
    {
        if (opcode != 0u || target == null)
        {
            return 0;
        }

        nint userData = WaylandBindings.ProxyGetUserData((nint)target);
        if (userData == 0)
        {
            return 0;
        }

        GCHandle handle = GCHandle.FromIntPtr(userData);
        if (!handle.IsAllocated || handle.Target is not FramePacer self || self._disposed)
        {
            return 0;
        }

        nint callbackProxy = (nint)target;
        if (self._frameCallback == callbackProxy)
        {
            self._frameCallback = 0;
        }

        WaylandBindings.ProxyDestroy(callbackProxy);
        self._events.Enqueue(new WindowEvent.Wakeup());
        return 0;
    }
}
