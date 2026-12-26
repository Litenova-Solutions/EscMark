using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using EscMark.Wayland.Abstractions.Surface;
using EscMark.Wayland.Abstractions.Windowing;
using EscMark.Wayland.Connection;
using EscMark.Wayland.Interop;

namespace EscMark.Wayland.Shell;

/// <summary>
/// Manages <c>wl_surface</c>, <c>xdg_wm_base</c>, <c>xdg_surface</c>, <c>xdg_toplevel</c>, and optional <c>zxdg_toplevel_decoration_v1</c>.
/// </summary>
internal sealed unsafe class XdgShellWindow : IDisposable
{
    private const int TargetXdgWmBase = 1;
    private const int TargetXdgSurface = 2;
    private const int TargetXdgToplevel = 3;
    private const int TargetDecoration = 4;

    private readonly WaylandConnection _connection;
    private readonly WaylandGlobals _globals;
    private readonly WaylandProtocolTables _tables;
    private readonly WaylandEventQueue _events;
    private readonly Action<bool> _onConfigured;
    private GCHandle _selfHandle;

    private nint _surface;
    private nint _xdgSurface;
    private nint _xdgToplevel;
    private nint _decoration;

    private int _logicalWidth;
    private int _logicalHeight;
    private int _pendingConfigureWidth;
    private int _pendingConfigureHeight;
    private bool _pendingMaximized;
    private bool _isMaximized;
    private bool _initialConfigured;
    private bool _useNativeFrame;
    private bool _disposed;

    public XdgShellWindow(
        WaylandConnection connection,
        WaylandGlobals globals,
        WaylandProtocolTables tables,
        WaylandEventQueue events,
        WindowOptions options,
        Action<bool> onConfigured)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(globals);
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(onConfigured);

        _connection = connection;
        _globals = globals;
        _tables = tables;
        _events = events;
        _onConfigured = onConfigured;
        _logicalWidth = Math.Max(options.MinWidth, options.LogicalWidth);
        _logicalHeight = Math.Max(options.MinHeight, options.LogicalHeight);
        _useNativeFrame = options.UseNativeFrame;
        _selfHandle = GCHandle.Alloc(this);

        AttachDispatcher(_globals.XdgWmBase, TargetXdgWmBase);

        Span<WaylandBindings.WlArgument> surfArgs = stackalloc WaylandBindings.WlArgument[1];
        surfArgs[0].O = 0;
        _surface = WaylandBindings.MarshalArgs(_globals.Compositor, 0u, _tables.WlSurface, _globals.CompositorVersion, 0u, surfArgs);

        Span<WaylandBindings.WlArgument> xdgSurfArgs = stackalloc WaylandBindings.WlArgument[2];
        xdgSurfArgs[0].O = 0;
        xdgSurfArgs[1].O = _surface;
        _xdgSurface = WaylandBindings.MarshalArgs(_globals.XdgWmBase, 2u, _tables.XdgSurface, _globals.XdgWmBaseVersion, 0u, xdgSurfArgs);
        AttachDispatcher(_xdgSurface, TargetXdgSurface);

        Span<WaylandBindings.WlArgument> tlArgs = stackalloc WaylandBindings.WlArgument[1];
        tlArgs[0].O = 0;
        _xdgToplevel = WaylandBindings.MarshalArgs(_xdgSurface, 1u, _tables.XdgToplevel, _globals.XdgWmBaseVersion, 0u, tlArgs);
        AttachDispatcher(_xdgToplevel, TargetXdgToplevel);

        Utf8Marshaler.MarshalStringRequest(_xdgToplevel, 2u, options.Title);
        Utf8Marshaler.MarshalStringRequest(_xdgToplevel, 3u, options.AppId);

        Span<WaylandBindings.WlArgument> minArgs = stackalloc WaylandBindings.WlArgument[2];
        minArgs[0].I = options.MinWidth;
        minArgs[1].I = options.MinHeight;
        WaylandBindings.MarshalArgs(_xdgToplevel, 8u, null, _globals.XdgWmBaseVersion, 0u, minArgs);

        if (_globals.DecorationManager != 0)
        {
            Span<WaylandBindings.WlArgument> decArgs = stackalloc WaylandBindings.WlArgument[2];
            decArgs[0].O = 0;
            decArgs[1].O = _xdgToplevel;
            _decoration = WaylandBindings.MarshalArgs(_globals.DecorationManager, 1u, _tables.ZxdgToplevelDecorationV1, 1u, 0u, decArgs);
            if (_decoration != 0)
            {
                AttachDispatcher(_decoration, TargetDecoration);
                Span<WaylandBindings.WlArgument> modeArgs = stackalloc WaylandBindings.WlArgument[1];
                modeArgs[0].U = _useNativeFrame
                    ? WaylandProtocolTables.ZxdgDecorationModeServerSide
                    : WaylandProtocolTables.ZxdgDecorationModeClientSide;
                WaylandBindings.MarshalArgs(_decoration, 1u, null, 1u, 0u, modeArgs);
            }
        }
    }

    public nint Surface => _surface;

    public SurfaceSize LogicalSize => new(_logicalWidth, _logicalHeight);

    public bool IsMaximized => _isMaximized;

    public bool InitialConfigured => _initialConfigured;

    public bool UseNativeFrame => _useNativeFrame;

    public void CommitInitialEmptySurface()
    {
        WaylandBindings.MarshalVoid(_surface, 6u);
        _connection.Roundtrip();

        int attempts = 0;
        while (!_initialConfigured && attempts < 10)
        {
            attempts++;
            if (_connection.Dispatch() < 0)
            {
                break;
            }
        }
    }

    public void SetTitle(string title)
    {
        if (_disposed || _xdgToplevel == 0)
        {
            return;
        }

        Utf8Marshaler.MarshalStringRequest(_xdgToplevel, 2u, title);
        _connection.Flush();
    }

    public void SetNativeFrame(bool useNativeFrame)
    {
        _useNativeFrame = useNativeFrame;
        if (_disposed || _decoration == 0)
        {
            return;
        }

        Span<WaylandBindings.WlArgument> args = stackalloc WaylandBindings.WlArgument[1];
        args[0].U = useNativeFrame
            ? WaylandProtocolTables.ZxdgDecorationModeServerSide
            : WaylandProtocolTables.ZxdgDecorationModeClientSide;
        WaylandBindings.MarshalArgs(_decoration, 1u, null, WaylandBindings.ProxyGetVersion(_decoration), 0u, args);
        WaylandBindings.MarshalVoid(_surface, 6u);
        _connection.Flush();
    }

    public void Minimize()
    {
        if (_disposed || _xdgToplevel == 0)
        {
            return;
        }

        WaylandBindings.MarshalVoid(_xdgToplevel, 13u);
        _connection.Flush();
    }

    public void ToggleMaximize()
    {
        if (_disposed || _xdgToplevel == 0)
        {
            return;
        }

        WaylandBindings.MarshalVoid(_xdgToplevel, _isMaximized ? 10u : 9u);
        _connection.Flush();
    }

    public void StartInteractiveMove(uint serial)
    {
        if (_disposed || _xdgToplevel == 0 || _globals.Seat == 0)
        {
            return;
        }

        Span<WaylandBindings.WlArgument> args = stackalloc WaylandBindings.WlArgument[2];
        args[0].O = _globals.Seat;
        args[1].U = serial;
        WaylandBindings.MarshalArgs(_xdgToplevel, 5u, null, _globals.XdgWmBaseVersion, 0u, args);
        _connection.Flush();
    }

    public void StartInteractiveResize(uint serial, WindowHitRegion region)
    {
        uint edges = MapResizeEdge(region);
        if (_disposed || _xdgToplevel == 0 || _globals.Seat == 0 || edges == WaylandProtocolTables.XdgToplevelResizeEdgeNone)
        {
            return;
        }

        Span<WaylandBindings.WlArgument> args = stackalloc WaylandBindings.WlArgument[3];
        args[0].O = _globals.Seat;
        args[1].U = serial;
        args[2].U = edges;
        WaylandBindings.MarshalArgs(_xdgToplevel, 6u, null, _globals.XdgWmBaseVersion, 0u, args);
        _connection.Flush();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Utf8Marshaler.DestroyProxy(ref _decoration, releaseOpcode: 0u, hasDestructor: true);
        Utf8Marshaler.DestroyProxy(ref _xdgToplevel, releaseOpcode: 0u, hasDestructor: true);
        Utf8Marshaler.DestroyProxy(ref _xdgSurface, releaseOpcode: 0u, hasDestructor: true);
        Utf8Marshaler.DestroyProxy(ref _surface, releaseOpcode: 0u, hasDestructor: true);

        if (_selfHandle.IsAllocated)
        {
            _selfHandle.Free();
        }
    }

    private void AttachDispatcher(nint proxy, int targetTag)
    {
        _ = WaylandBindings.ProxyAddDispatcher(
            proxy,
            &ShellDispatcher,
            (void*)(nint)targetTag,
            (void*)GCHandle.ToIntPtr(_selfHandle));
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ShellDispatcher(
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
        if (!handle.IsAllocated || handle.Target is not XdgShellWindow self || self._disposed)
        {
            return 0;
        }

        switch ((int)(nint)implementation)
        {
            case TargetXdgWmBase:
                if (opcode == 0u)
                {
                    Span<WaylandBindings.WlArgument> pongArgs = stackalloc WaylandBindings.WlArgument[1];
                    pongArgs[0].U = args[0].U;
                    WaylandBindings.MarshalArgs(self._globals.XdgWmBase, 3u, null, self._globals.XdgWmBaseVersion, 0u, pongArgs);
                    self._connection.Flush();
                }

                break;

            case TargetXdgToplevel:
                self.HandleToplevelEvent(opcode, args);
                break;

            case TargetXdgSurface:
                self.HandleXdgSurfaceEvent(opcode, args);
                break;
        }

        return 0;
    }

    private void HandleToplevelEvent(uint opcode, WaylandBindings.WlArgument* args)
    {
        if (opcode == 0u)
        {
            _pendingConfigureWidth = args[0].I;
            _pendingConfigureHeight = args[1].I;
            bool maximized = false;
            WaylandBindings.WlArray* states = args[2].A;
            if (states is not null && states->Data is not null && states->Size >= 4)
            {
                int count = (int)(states->Size / 4);
                uint* statePtr = (uint*)states->Data;
                for (int i = 0; i < count; i++)
                {
                    if (statePtr[i] == WaylandProtocolTables.XdgToplevelStateMaximized)
                    {
                        maximized = true;
                        break;
                    }
                }
            }

            _pendingMaximized = maximized;
        }
        else if (opcode == 1u)
        {
            _events.Enqueue(new WindowEvent.CloseRequested());
        }
    }

    private void HandleXdgSurfaceEvent(uint opcode, WaylandBindings.WlArgument* args)
    {
        if (opcode != 0u)
        {
            return;
        }

        Span<WaylandBindings.WlArgument> ackArgs = stackalloc WaylandBindings.WlArgument[1];
        ackArgs[0].U = args[0].U;
        WaylandBindings.MarshalArgs(_xdgSurface, 4u, null, _globals.XdgWmBaseVersion, 0u, ackArgs);

        _isMaximized = _pendingMaximized;
        int nextW = _pendingConfigureWidth > 0 ? _pendingConfigureWidth : _logicalWidth;
        int nextH = _pendingConfigureHeight > 0 ? _pendingConfigureHeight : _logicalHeight;
        bool sizeChanged = nextW != _logicalWidth || nextH != _logicalHeight;
        _logicalWidth = Math.Max(1, nextW);
        _logicalHeight = Math.Max(1, nextH);

        bool wasConfigured = _initialConfigured;
        _initialConfigured = true;
        if (wasConfigured)
        {
            _onConfigured(sizeChanged);
        }
    }

    private static uint MapResizeEdge(WindowHitRegion region) => region switch
    {
        WindowHitRegion.ResizeTop => WaylandProtocolTables.XdgToplevelResizeEdgeTop,
        WindowHitRegion.ResizeBottom => WaylandProtocolTables.XdgToplevelResizeEdgeBottom,
        WindowHitRegion.ResizeLeft => WaylandProtocolTables.XdgToplevelResizeEdgeLeft,
        WindowHitRegion.ResizeRight => WaylandProtocolTables.XdgToplevelResizeEdgeRight,
        WindowHitRegion.ResizeTopLeft => WaylandProtocolTables.XdgToplevelResizeEdgeTopLeft,
        WindowHitRegion.ResizeTopRight => WaylandProtocolTables.XdgToplevelResizeEdgeTopRight,
        WindowHitRegion.ResizeBottomLeft => WaylandProtocolTables.XdgToplevelResizeEdgeBottomLeft,
        WindowHitRegion.ResizeBottomRight => WaylandProtocolTables.XdgToplevelResizeEdgeBottomRight,
        _ => WaylandProtocolTables.XdgToplevelResizeEdgeNone,
    };
}
