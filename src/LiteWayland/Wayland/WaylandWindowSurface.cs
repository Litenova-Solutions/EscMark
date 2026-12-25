using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using LiteWayland.Abstractions.Surface;
using LiteWayland.Abstractions.Windowing;
using LiteWayland.Interop;
using LiteWayland.Raster;

namespace LiteWayland.Wayland;

/// <summary>
/// Direct <c>libwayland-client</c> + <c>xdg-shell</c> + <c>wl_shm</c> desktop window implementing <see cref="IWindowSurface"/>.
/// </summary>
internal sealed unsafe class WaylandWindowSurface : IWindowSurface
{
    private const int TargetRegistry = 1;
    private const int TargetXdgWmBase = 2;
    private const int TargetXdgSurface = 3;
    private const int TargetXdgToplevel = 4;
    private const int TargetWlSurface = 5;
    private const int TargetFractionalScale = 6;
    private const int TargetSeat = 7;
    private const int TargetPointer = 8;
    private const int TargetKeyboard = 9;
    private const int TargetDecoration = 10;
    private const int TargetFrameCallback = 11;

    private readonly Queue<WindowEvent> _events = new();
    private readonly Lock _eventLock = new();
    private readonly SimdFramebufferCanvas _canvas = new();
    private readonly XkbKeyboardMapper _keyboard = new();
    private readonly WaylandProtocolTables _tables;
    private readonly WindowOptions _options;

    private GCHandle _selfHandle;
    private nint _display;
    private nint _registry;
    private nint _compositor;
    private uint _compositorVersion;
    private nint _shm;
    private nint _seat;
    private uint _seatVersion;
    private nint _dataDeviceManager;
    private nint _xdgWmBase;
    private uint _xdgWmBaseVersion;
    private nint _decorationManager;
    private nint _fractionalScaleManager;
    private nint _viewporter;
    private nint _cursorShapeManager;

    private nint _surface;
    private nint _xdgSurface;
    private nint _xdgToplevel;
    private nint _decoration;
    private nint _fractionalScale;
    private nint _viewport;
    private nint _pointer;
    private nint _keyboardProxy;

    private ShmBufferPool? _shmPool;
    private nint _currentWlBuffer;
    private nint _frameCallback;
    private bool _framePrepared;
    private WaylandClipboard? _clipboard;
    private WaylandCursorController? _cursorController;

    private int _wakeFd = -1;
    private int _logicalWidth;
    private int _logicalHeight;
    private int _physicalWidth;
    private int _physicalHeight;
    private float _dpiScale;
    private bool _hasFractionalScaleEvent;
    private int _pendingConfigureWidth;
    private int _pendingConfigureHeight;
    private bool _pendingMaximized;
    private bool _isMaximized;
    private bool _initialConfigured;
    private bool _needsBufferRebind;
    private bool _useNativeFrame;
    private bool _disposed;

    private Func<int, int, int, int, WindowHitRegion>? _hitTestClassifier;
    private SurfaceCursor _requestedCursor = SurfaceCursor.Arrow;

    private double _pointerLogicalX;
    private double _pointerLogicalY;
    private bool _primaryButtonHeld;
    private uint _lastInputSerial;
    private uint _lastPointerEnterSerial;
    private long _lastClickMs;
    private int _lastClickX;
    private int _lastClickY;
    private int _lastClickButton;
    private int _clickCount;

    private bool _hasPendingScrollV120;
    private bool _hasPendingScrollH120;
    private int _pendingScrollV120;
    private int _pendingScrollH120;
    private float _pendingScrollV;
    private float _pendingScrollH;

    /// <summary>Connects to the active Wayland compositor and creates an interactive <c>xdg_toplevel</c> window.</summary>
    /// <param name="options">Window dimensions, title, app ID, and chrome preferences.</param>
    public WaylandWindowSurface(WindowOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!WaylandBindings.TryEnsureLoaded())
        {
            throw new InvalidOperationException("libwayland-client.so.0 could not be loaded.");
        }

        _options = options;
        _tables = WaylandProtocolTables.Instance;
        _logicalWidth = Math.Max(options.MinWidth, options.LogicalWidth);
        _logicalHeight = Math.Max(options.MinHeight, options.LogicalHeight);
        _dpiScale = options.InitialDpiScale > 0.25f ? options.InitialDpiScale : 1.0f;
        _useNativeFrame = options.UseNativeFrame;

        _selfHandle = GCHandle.Alloc(this);
        try
        {
            InitializeWaylandConnection();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <inheritdoc />
    public ISurfaceCanvas Canvas => _canvas;

    /// <inheritdoc />
    public SurfaceSize LogicalSize => new(_logicalWidth, _logicalHeight);

    /// <inheritdoc />
    public SurfaceSize PhysicalSize => new(_physicalWidth, _physicalHeight);

    /// <inheritdoc />
    public float DpiScale => _dpiScale;

    /// <inheritdoc />
    public string BackendName => "Linux (Wayland SHM)";

    /// <inheritdoc />
    public bool IsMaximized => _isMaximized;

    /// <inheritdoc />
    public bool IsFramePending => _frameCallback != 0;

    /// <inheritdoc />
    public void PrepareFrame()
    {
        if (_disposed || _shmPool is null)
        {
            return;
        }

        if (_needsBufferRebind)
        {
            ReallocateAndBindBackbuffer();
        }

        if (_framePrepared && _currentWlBuffer != 0)
        {
            return;
        }

        if (_display != 0)
        {
            WaylandBindings.DisplayDispatchPending(_display);
        }

        if (AcquireAndBindFreeBackbuffer())
        {
            return;
        }

        // All 4 pool slots are still held by the compositor: wait briefly for wl_buffer.release
        // so we never mutate pixels currently being scanned out.
        long deadlineMs = Environment.TickCount64 + 100;
        while (!_disposed && Environment.TickCount64 < deadlineMs)
        {
            if (_display != 0)
            {
                if (WaylandBindings.DisplayPrepareRead(_display) == 0)
                {
                    WaylandBindings.DisplayFlush(_display);
                    LibcBindings.PollFd pfd = new()
                    {
                        Fd = WaylandBindings.DisplayGetFd(_display),
                        Events = LibcBindings.PollIn,
                    };
                    if (LibcBindings.Poll(&pfd, 1, 8) > 0 && (pfd.Revents & LibcBindings.PollIn) != 0)
                    {
                        if (WaylandBindings.DisplayReadEvents(_display) == 0)
                        {
                            WaylandBindings.DisplayDispatchPending(_display);
                        }
                    }
                    else
                    {
                        WaylandBindings.DisplayCancelRead(_display);
                    }
                }
                else
                {
                    WaylandBindings.DisplayDispatchPending(_display);
                }
            }

            if (AcquireAndBindFreeBackbuffer())
            {
                return;
            }
        }
    }

    /// <inheritdoc />
    public void SetHitTestClassifier(Func<int, int, int, int, WindowHitRegion>? classifier)
        => _hitTestClassifier = classifier;

    /// <inheritdoc />
    public bool TryPollEvent(out WindowEvent? windowEvent)
    {
        if (!_disposed && _display != 0)
        {
            WaylandBindings.DisplayDispatchPending(_display);
            FlushKeyboardRepeat();
        }

        lock (_eventLock)
        {
            if (_events.Count > 0)
            {
                windowEvent = _events.Dequeue();
                return true;
            }
        }

        windowEvent = null;
        return false;
    }

    /// <inheritdoc />
    public bool WaitEvent(int timeoutMs, out WindowEvent? windowEvent)
    {
        if (TryPollEvent(out windowEvent))
        {
            return true;
        }

        if (_disposed || _display == 0)
        {
            windowEvent = null;
            return false;
        }

        long startMs = Environment.TickCount64;
        int remainingMs = Math.Max(0, timeoutMs);
        LibcBindings.PollFd* fds = stackalloc LibcBindings.PollFd[2];

        while (!_disposed)
        {
            int repeatWait = _keyboard.GetRepeatWaitMs(Environment.TickCount64);
            int pollTimeout = remainingMs;
            if (repeatWait >= 0 && (pollTimeout < 0 || repeatWait < pollTimeout))
            {
                pollTimeout = repeatWait;
            }

            while (WaylandBindings.DisplayPrepareRead(_display) != 0)
            {
                WaylandBindings.DisplayDispatchPending(_display);
                FlushKeyboardRepeat();
                if (TryDequeueEvent(out windowEvent))
                {
                    return true;
                }
            }

            WaylandBindings.DisplayFlush(_display);

            fds[0].Fd = WaylandBindings.DisplayGetFd(_display);
            fds[0].Events = LibcBindings.PollIn;
            fds[0].Revents = 0;

            nuint nfds = 1;
            if (_wakeFd >= 0)
            {
                fds[1].Fd = _wakeFd;
                fds[1].Events = LibcBindings.PollIn;
                fds[1].Revents = 0;
                nfds = 2;
            }

            int pollResult = LibcBindings.Poll(fds, nfds, pollTimeout);
            if (pollResult > 0 && (fds[0].Revents & LibcBindings.PollIn) != 0)
            {
                if (WaylandBindings.DisplayReadEvents(_display) == 0)
                {
                    WaylandBindings.DisplayDispatchPending(_display);
                }
            }
            else
            {
                WaylandBindings.DisplayCancelRead(_display);
                if (pollResult > 0 && (fds[0].Revents & (LibcBindings.PollErr | LibcBindings.PollHup)) != 0)
                {
                    EnqueueEvent(new WindowEvent.CloseRequested());
                }
            }

            if (nfds == 2 && pollResult > 0 && (fds[1].Revents & LibcBindings.PollIn) != 0)
            {
                DrainWakeFd();
                EnqueueEvent(new WindowEvent.Wakeup());
            }

            FlushKeyboardRepeat();
            if (TryDequeueEvent(out windowEvent))
            {
                return true;
            }

            long elapsed = Environment.TickCount64 - startMs;
            if (timeoutMs >= 0 && elapsed >= timeoutMs)
            {
                windowEvent = null;
                return false;
            }

            if (timeoutMs >= 0)
            {
                remainingMs = (int)Math.Max(0, timeoutMs - elapsed);
            }
        }

        windowEvent = null;
        return false;
    }

    /// <inheritdoc />
    public void Wake()
    {
        int fd = Volatile.Read(ref _wakeFd);
        if (fd < 0)
        {
            return;
        }

        ulong increment = 1;
        _ = LibcBindings.Write(fd, &increment, (nuint)sizeof(ulong));
    }

    /// <inheritdoc />
    public void Present()
    {
        if (_disposed || _surface == 0 || _shmPool is null)
        {
            return;
        }

        if (!_framePrepared || _currentWlBuffer == 0)
        {
            return;
        }

        nint buffer = _currentWlBuffer;
        SurfaceRect damage = _canvas.ConsumeDamageRect();
        if (damage.IsEmpty)
        {
            damage = new SurfaceRect(0, 0, _physicalWidth, _physicalHeight);
        }

        ApplyViewportOrScale();

        // Request compositor VSync pacing callback before commit so continuous scrolling/motion
        // coalesces cleanly to the display refresh rate with zero mid-scanout tearing or flashing.
        if (_frameCallback == 0)
        {
            Span<WaylandBindings.WlArgument> frameArgs = stackalloc WaylandBindings.WlArgument[1];
            frameArgs[0].O = 0;
            _frameCallback = WaylandBindings.MarshalArgs(_surface, 3u, _tables.WlCallback, 1u, 0u, frameArgs);
            if (_frameCallback != 0)
            {
                AttachDispatcher(_frameCallback, TargetFrameCallback);
            }
        }

        // wl_surface.attach(buffer, 0, 0) - opcode 1
        Span<WaylandBindings.WlArgument> attachArgs = stackalloc WaylandBindings.WlArgument[3];
        attachArgs[0].O = buffer;
        attachArgs[1].I = 0;
        attachArgs[2].I = 0;
        WaylandBindings.MarshalArgs(_surface, 1u, null, WaylandBindings.ProxyGetVersion(_surface), 0u, attachArgs);

        // wl_surface.damage_buffer (opcode 9, v4+) or wl_surface.damage (opcode 2)
        Span<WaylandBindings.WlArgument> dmgArgs = stackalloc WaylandBindings.WlArgument[4];
        if (_compositorVersion >= 4u)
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
            dmgArgs[2].I = _logicalWidth;
            dmgArgs[3].I = _logicalHeight;
            WaylandBindings.MarshalArgs(_surface, 2u, null, WaylandBindings.ProxyGetVersion(_surface), 0u, dmgArgs);
        }

        // wl_surface.commit - opcode 6
        WaylandBindings.MarshalVoid(_surface, 6u);
        _shmPool.MarkCurrentBusy();
        _framePrepared = false;
        _currentWlBuffer = 0;
        WaylandBindings.DisplayFlush(_display);
    }

    /// <inheritdoc />
    public void SetTitle(string title)
    {
        if (_disposed || _xdgToplevel == 0)
        {
            return;
        }

        SendUtf8String(_xdgToplevel, 2u, title ?? string.Empty);
        WaylandBindings.DisplayFlush(_display);
    }

    /// <inheritdoc />
    public void SetCursor(SurfaceCursor cursor)
    {
        _requestedCursor = cursor;
        if (_disposed || _cursorController is null)
        {
            return;
        }

        _cursorController.SetCursor(cursor);
        WaylandBindings.DisplayFlush(_display);
    }

    /// <inheritdoc />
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
        WaylandBindings.DisplayFlush(_display);
    }

    /// <inheritdoc />
    public void Minimize()
    {
        if (_disposed || _xdgToplevel == 0)
        {
            return;
        }

        WaylandBindings.MarshalVoid(_xdgToplevel, 13u);
        WaylandBindings.DisplayFlush(_display);
    }

    /// <inheritdoc />
    public void ToggleMaximize()
    {
        if (_disposed || _xdgToplevel == 0)
        {
            return;
        }

        // xdg_toplevel.set_maximized = 9, unset_maximized = 10
        WaylandBindings.MarshalVoid(_xdgToplevel, _isMaximized ? 10u : 9u);
        WaylandBindings.DisplayFlush(_display);
    }

    /// <inheritdoc />
    public void SetClipboardText(string text)
    {
        if (_disposed || _clipboard is null)
        {
            return;
        }

        _clipboard.SetText(text ?? string.Empty, _lastInputSerial);
    }

    /// <inheritdoc />
    public string? GetClipboardText()
    {
        if (_disposed || _clipboard is null)
        {
            return null;
        }

        return _clipboard.GetText();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _canvas.Dispose();
        _cursorController?.Dispose();
        _clipboard?.Dispose();
        _shmPool?.Dispose();
        _keyboard.Dispose();

        DestroyProxy(ref _frameCallback, releaseOpcode: 0u, hasDestructor: false);
        DestroyProxy(ref _pointer, releaseOpcode: 1u, hasDestructor: _seatVersion >= 3u);
        DestroyProxy(ref _keyboardProxy, releaseOpcode: 0u, hasDestructor: _seatVersion >= 3u);
        DestroyProxy(ref _decoration, releaseOpcode: 0u, hasDestructor: true);
        DestroyProxy(ref _xdgToplevel, releaseOpcode: 0u, hasDestructor: true);
        DestroyProxy(ref _xdgSurface, releaseOpcode: 0u, hasDestructor: true);
        DestroyProxy(ref _viewport, releaseOpcode: 0u, hasDestructor: true);
        DestroyProxy(ref _fractionalScale, releaseOpcode: 0u, hasDestructor: true);
        DestroyProxy(ref _surface, releaseOpcode: 0u, hasDestructor: true);
        DestroyProxy(ref _cursorShapeManager, releaseOpcode: 0u, hasDestructor: true);
        DestroyProxy(ref _viewporter, releaseOpcode: 0u, hasDestructor: true);
        DestroyProxy(ref _fractionalScaleManager, releaseOpcode: 0u, hasDestructor: true);
        DestroyProxy(ref _decorationManager, releaseOpcode: 0u, hasDestructor: true);
        DestroyProxy(ref _xdgWmBase, releaseOpcode: 0u, hasDestructor: true);
        DestroyProxy(ref _dataDeviceManager, releaseOpcode: 0u, hasDestructor: false);
        DestroyProxy(ref _seat, releaseOpcode: 3u, hasDestructor: _seatVersion >= 5u);
        DestroyProxy(ref _shm, releaseOpcode: 0u, hasDestructor: false);
        DestroyProxy(ref _compositor, releaseOpcode: 0u, hasDestructor: false);
        DestroyProxy(ref _registry, releaseOpcode: 0u, hasDestructor: false);

        if (_display != 0)
        {
            WaylandBindings.DisplayDisconnect(_display);
            _display = 0;
        }

        int wakeFd = Interlocked.Exchange(ref _wakeFd, -1);
        if (wakeFd >= 0)
        {
            _ = LibcBindings.Close(wakeFd);
        }

        if (_selfHandle.IsAllocated)
        {
            _selfHandle.Free();
        }
    }

    private void InitializeWaylandConnection()
    {
        _display = WaylandBindings.DisplayConnect(null);
        if (_display == 0)
        {
            throw new InvalidOperationException("Failed to connect to the Wayland display compositor.");
        }

        _wakeFd = LibcBindings.EventFd(0u, LibcBindings.EfdNonblock | LibcBindings.EfdCloexec);

        // wl_display.get_registry (opcode 1)
        Span<WaylandBindings.WlArgument> regArgs = stackalloc WaylandBindings.WlArgument[1];
        regArgs[0].O = 0;
        _registry = WaylandBindings.MarshalArgs(_display, 1u, _tables.WlRegistry, 1u, 0u, regArgs);
        if (_registry == 0)
        {
            throw new InvalidOperationException("Failed to obtain wl_registry.");
        }

        AttachDispatcher(_registry, TargetRegistry);
        if (WaylandBindings.DisplayRoundtrip(_display) < 0)
        {
            throw new InvalidOperationException("Initial Wayland registry roundtrip failed.");
        }

        if (_compositor == 0 || _shm == 0 || _xdgWmBase == 0)
        {
            throw new InvalidOperationException("Wayland compositor is missing required wl_compositor, wl_shm, or xdg_wm_base globals.");
        }

        AttachDispatcher(_xdgWmBase, TargetXdgWmBase);

        // wl_compositor.create_surface (opcode 0)
        Span<WaylandBindings.WlArgument> surfArgs = stackalloc WaylandBindings.WlArgument[1];
        surfArgs[0].O = 0;
        _surface = WaylandBindings.MarshalArgs(_compositor, 0u, _tables.WlSurface, _compositorVersion, 0u, surfArgs);
        AttachDispatcher(_surface, TargetWlSurface);

        if (_fractionalScaleManager != 0)
        {
            Span<WaylandBindings.WlArgument> fsArgs = stackalloc WaylandBindings.WlArgument[2];
            fsArgs[0].O = 0;
            fsArgs[1].O = _surface;
            _fractionalScale = WaylandBindings.MarshalArgs(_fractionalScaleManager, 1u, _tables.WpFractionalScaleV1, 1u, 0u, fsArgs);
            if (_fractionalScale != 0)
            {
                AttachDispatcher(_fractionalScale, TargetFractionalScale);
            }
        }

        if (_viewporter != 0)
        {
            Span<WaylandBindings.WlArgument> vpArgs = stackalloc WaylandBindings.WlArgument[2];
            vpArgs[0].O = 0;
            vpArgs[1].O = _surface;
            _viewport = WaylandBindings.MarshalArgs(_viewporter, 1u, _tables.WpViewport, 1u, 0u, vpArgs);
        }

        // xdg_wm_base.get_xdg_surface (opcode 2)
        Span<WaylandBindings.WlArgument> xdgSurfArgs = stackalloc WaylandBindings.WlArgument[2];
        xdgSurfArgs[0].O = 0;
        xdgSurfArgs[1].O = _surface;
        _xdgSurface = WaylandBindings.MarshalArgs(_xdgWmBase, 2u, _tables.XdgSurface, _xdgWmBaseVersion, 0u, xdgSurfArgs);
        AttachDispatcher(_xdgSurface, TargetXdgSurface);

        // xdg_surface.get_toplevel (opcode 1)
        Span<WaylandBindings.WlArgument> tlArgs = stackalloc WaylandBindings.WlArgument[1];
        tlArgs[0].O = 0;
        _xdgToplevel = WaylandBindings.MarshalArgs(_xdgSurface, 1u, _tables.XdgToplevel, _xdgWmBaseVersion, 0u, tlArgs);
        AttachDispatcher(_xdgToplevel, TargetXdgToplevel);

        SendUtf8String(_xdgToplevel, 2u, _options.Title);
        SendUtf8String(_xdgToplevel, 3u, _options.AppId);

        Span<WaylandBindings.WlArgument> minArgs = stackalloc WaylandBindings.WlArgument[2];
        minArgs[0].I = _options.MinWidth;
        minArgs[1].I = _options.MinHeight;
        WaylandBindings.MarshalArgs(_xdgToplevel, 8u, null, _xdgWmBaseVersion, 0u, minArgs);

        if (_decorationManager != 0)
        {
            Span<WaylandBindings.WlArgument> decArgs = stackalloc WaylandBindings.WlArgument[2];
            decArgs[0].O = 0;
            decArgs[1].O = _xdgToplevel;
            _decoration = WaylandBindings.MarshalArgs(_decorationManager, 1u, _tables.ZxdgToplevelDecorationV1, 1u, 0u, decArgs);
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

        if (_seat != 0)
        {
            AttachDispatcher(_seat, TargetSeat);
            if (_dataDeviceManager != 0)
            {
                _clipboard = new WaylandClipboard(_display, _dataDeviceManager, _seat);
            }
        }

        // Initial empty commit to receive compositor configure + preferred scale
        WaylandBindings.MarshalVoid(_surface, 6u);
        WaylandBindings.DisplayRoundtrip(_display);

        int attempts = 0;
        while (!_initialConfigured && attempts < 10)
        {
            attempts++;
            if (WaylandBindings.DisplayDispatch(_display) < 0)
            {
                break;
            }
        }

        _shmPool = new ShmBufferPool(_shm);
        ReallocateAndBindBackbuffer();
    }

    private void ReallocateAndBindBackbuffer()
    {
        if (_shmPool is null)
        {
            return;
        }

        DestroyProxy(ref _frameCallback, releaseOpcode: 0u, hasDestructor: false);
        _physicalWidth = Math.Max(1, (int)MathF.Round(_logicalWidth * _dpiScale));
        _physicalHeight = Math.Max(1, (int)MathF.Round(_logicalHeight * _dpiScale));
        _shmPool.EnsureSize(_physicalWidth, _physicalHeight);
        UpdateOpaqueRegion();
        _framePrepared = false;
        _currentWlBuffer = 0;
        _ = AcquireAndBindFreeBackbuffer();
        _needsBufferRebind = false;
    }

    private bool AcquireAndBindFreeBackbuffer()
    {
        if (_shmPool is null)
        {
            return false;
        }

        if (_shmPool.TryAcquireFreeBackBuffer(out nint wlBuffer, out uint* pixels, out int stride))
        {
            _currentWlBuffer = wlBuffer;
            _framePrepared = true;
            _canvas.BindUnmanagedBuffer(pixels, _physicalWidth, _physicalHeight, stride);
            return true;
        }

        return false;
    }

    private void UpdateOpaqueRegion()
    {
        if (_compositor == 0 || _surface == 0 || _tables.WlRegion == null)
        {
            return;
        }

        Span<WaylandBindings.WlArgument> createArgs = stackalloc WaylandBindings.WlArgument[1];
        createArgs[0].O = 0;
        nint region = WaylandBindings.MarshalArgs(_compositor, 1u, _tables.WlRegion, 1u, 0u, createArgs);
        if (region == 0)
        {
            return;
        }

        // wl_region.add(0, 0, logicalWidth, logicalHeight) - opcode 1
        Span<WaylandBindings.WlArgument> addArgs = stackalloc WaylandBindings.WlArgument[4];
        addArgs[0].I = 0;
        addArgs[1].I = 0;
        addArgs[2].I = _logicalWidth;
        addArgs[3].I = _logicalHeight;
        WaylandBindings.MarshalArgs(region, 1u, null, 1u, 0u, addArgs);

        // wl_surface.set_opaque_region(region) - opcode 4
        Span<WaylandBindings.WlArgument> setArgs = stackalloc WaylandBindings.WlArgument[1];
        setArgs[0].O = region;
        WaylandBindings.MarshalArgs(_surface, 4u, null, WaylandBindings.ProxyGetVersion(_surface), 0u, setArgs);

        // wl_region.destroy - opcode 0
        WaylandBindings.MarshalVoid(region, 0u, WaylandBindings.MarshalFlagDestroy);
    }

    private void ApplyViewportOrScale()
    {
        if (_viewport != 0)
        {
            // wp_viewport.set_destination(logicalWidth, logicalHeight) - opcode 2
            Span<WaylandBindings.WlArgument> args = stackalloc WaylandBindings.WlArgument[2];
            args[0].I = _logicalWidth;
            args[1].I = _logicalHeight;
            WaylandBindings.MarshalArgs(_viewport, 2u, null, 1u, 0u, args);
        }
        else if (_compositorVersion >= 3u)
        {
            int intScale = Math.Max(1, (int)MathF.Round(_dpiScale));
            Span<WaylandBindings.WlArgument> args = stackalloc WaylandBindings.WlArgument[1];
            args[0].I = intScale;
            WaylandBindings.MarshalArgs(_surface, 8u, null, WaylandBindings.ProxyGetVersion(_surface), 0u, args);
        }
    }

    private void AttachDispatcher(nint proxy, int targetTag)
    {
        _ = WaylandBindings.ProxyAddDispatcher(
            proxy,
            &WaylandDispatcherCallback,
            (void*)(nint)targetTag,
            (void*)GCHandle.ToIntPtr(_selfHandle));
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WaylandDispatcherCallback(
        void* implementation,
        void* target,
        uint opcode,
        WaylandBindings.WlMessage* message,
        WaylandBindings.WlArgument* args)
    {
        nint selfPtr = WaylandBindings.ProxyGetUserData((nint)target);
        if (selfPtr == 0)
        {
            return 0;
        }

        GCHandle handle = GCHandle.FromIntPtr(selfPtr);
        if (!handle.IsAllocated || handle.Target is not WaylandWindowSurface self || self._disposed)
        {
            return 0;
        }

        int tag = (int)(nint)implementation;
        switch (tag)
        {
            case TargetRegistry:
                self.HandleRegistryEvent(opcode, args);
                break;
            case TargetXdgWmBase:
                self.HandleXdgWmBaseEvent(opcode, args);
                break;
            case TargetXdgSurface:
                self.HandleXdgSurfaceEvent(opcode, args);
                break;
            case TargetXdgToplevel:
                self.HandleXdgToplevelEvent(opcode, args);
                break;
            case TargetWlSurface:
                self.HandleWlSurfaceEvent(opcode, args);
                break;
            case TargetFractionalScale:
                self.HandleFractionalScaleEvent(opcode, args);
                break;
            case TargetSeat:
                self.HandleSeatEvent(opcode, args);
                break;
            case TargetPointer:
                self.HandlePointerEvent(opcode, args);
                break;
            case TargetKeyboard:
                self.HandleKeyboardEvent(opcode, args);
                break;
            case TargetDecoration:
                break;
            case TargetFrameCallback:
                self.HandleFrameCallbackEvent((nint)target, opcode);
                break;
        }

        return 0;
    }

    private void HandleFrameCallbackEvent(nint callbackProxy, uint opcode)
    {
        if (opcode != 0u)
        {
            return;
        }

        if (_frameCallback == callbackProxy)
        {
            _frameCallback = 0;
        }

        WaylandBindings.ProxyDestroy(callbackProxy);
        EnqueueEvent(new WindowEvent.Wakeup());
    }

    private void HandleRegistryEvent(uint opcode, WaylandBindings.WlArgument* args)
    {
        if (opcode != 0u)
        {
            return;
        }

        uint name = args[0].U;
        string? ifaceName = Marshal.PtrToStringUTF8((nint)args[1].S);
        uint version = args[2].U;
        if (string.IsNullOrEmpty(ifaceName))
        {
            return;
        }

        switch (ifaceName)
        {
            case "wl_compositor" when _compositor == 0:
                _compositorVersion = Math.Min(version, 6u);
                _compositor = BindGlobal(name, ifaceName, _tables.WlCompositor, _compositorVersion);
                break;

            case "wl_shm" when _shm == 0:
                _shm = BindGlobal(name, ifaceName, _tables.WlShm, 1u);
                break;

            case "wl_seat" when _seat == 0:
                _seatVersion = Math.Min(version, 8u);
                _seat = BindGlobal(name, ifaceName, _tables.WlSeat, _seatVersion);
                break;

            case "wl_data_device_manager" when _dataDeviceManager == 0:
                _dataDeviceManager = BindGlobal(name, ifaceName, _tables.WlDataDeviceManager, Math.Min(version, 3u));
                break;

            case "xdg_wm_base" when _xdgWmBase == 0:
                _xdgWmBaseVersion = Math.Min(version, 6u);
                _xdgWmBase = BindGlobal(name, ifaceName, _tables.XdgWmBase, _xdgWmBaseVersion);
                break;

            case "zxdg_decoration_manager_v1" when _decorationManager == 0:
                _decorationManager = BindGlobal(name, ifaceName, _tables.ZxdgDecorationManagerV1, 1u);
                break;

            case "wp_fractional_scale_manager_v1" when _fractionalScaleManager == 0:
                _fractionalScaleManager = BindGlobal(name, ifaceName, _tables.WpFractionalScaleManagerV1, 1u);
                break;

            case "wp_viewporter" when _viewporter == 0:
                _viewporter = BindGlobal(name, ifaceName, _tables.WpViewporter, 1u);
                break;

            case "wp_cursor_shape_manager_v1" when _cursorShapeManager == 0:
                _cursorShapeManager = BindGlobal(name, ifaceName, _tables.WpCursorShapeManagerV1, 1u);
                break;
        }
    }

    private nint BindGlobal(uint name, string ifaceName, WaylandBindings.WlInterface* iface, uint version)
    {
        byte[] utf8 = Encoding.UTF8.GetBytes(ifaceName + "\0");
        fixed (byte* namePtr = utf8)
        {
            Span<WaylandBindings.WlArgument> args = stackalloc WaylandBindings.WlArgument[4];
            args[0].U = name;
            args[1].S = namePtr;
            args[2].U = version;
            args[3].O = 0;
            return WaylandBindings.MarshalArgs(_registry, 0u, iface, version, 0u, args);
        }
    }

    private void HandleXdgWmBaseEvent(uint opcode, WaylandBindings.WlArgument* args)
    {
        if (opcode == 0u)
        {
            // ping -> pong (opcode 3)
            Span<WaylandBindings.WlArgument> pongArgs = stackalloc WaylandBindings.WlArgument[1];
            pongArgs[0].U = args[0].U;
            WaylandBindings.MarshalArgs(_xdgWmBase, 3u, null, _xdgWmBaseVersion, 0u, pongArgs);
            WaylandBindings.DisplayFlush(_display);
        }
    }

    private void HandleXdgToplevelEvent(uint opcode, WaylandBindings.WlArgument* args)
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
            EnqueueEvent(new WindowEvent.CloseRequested());
        }
    }

    private void HandleXdgSurfaceEvent(uint opcode, WaylandBindings.WlArgument* args)
    {
        if (opcode != 0u)
        {
            return;
        }

        uint serial = args[0].U;
        Span<WaylandBindings.WlArgument> ackArgs = stackalloc WaylandBindings.WlArgument[1];
        ackArgs[0].U = serial;
        WaylandBindings.MarshalArgs(_xdgSurface, 4u, null, _xdgWmBaseVersion, 0u, ackArgs);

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
            int nextPhysW = Math.Max(1, (int)MathF.Round(_logicalWidth * _dpiScale));
            int nextPhysH = Math.Max(1, (int)MathF.Round(_logicalHeight * _dpiScale));
            if (sizeChanged || nextPhysW != _physicalWidth || nextPhysH != _physicalHeight)
            {
                ReallocateAndBindBackbuffer();
                EmitResizedEvent();
            }
            else
            {
                EnqueueEvent(new WindowEvent.Exposed());
            }
        }
    }

    private void HandleWlSurfaceEvent(uint opcode, WaylandBindings.WlArgument* args)
    {
        // preferred_buffer_scale = opcode 2 (wl_surface v6+)
        if (opcode == 2u && !_hasFractionalScaleEvent)
        {
            int scale = args[0].I;
            if (scale > 0)
            {
                UpdateDpiScale(scale);
            }
        }
    }

    private void HandleFractionalScaleEvent(uint opcode, WaylandBindings.WlArgument* args)
    {
        if (opcode == 0u)
        {
            uint scale120 = args[0].U;
            if (scale120 > 0u)
            {
                _hasFractionalScaleEvent = true;
                UpdateDpiScale(scale120 / 120.0f);
            }
        }
    }

    private void UpdateDpiScale(float nextScale)
    {
        if (MathF.Abs(nextScale - _dpiScale) < 0.002f)
        {
            return;
        }

        _dpiScale = nextScale;
        if (_initialConfigured)
        {
            ReallocateAndBindBackbuffer();
            EmitResizedEvent();
        }
    }

    private void EmitResizedEvent()
    {
        EnqueueEvent(new WindowEvent.Resized
        {
            LogicalSize = LogicalSize,
            PhysicalSize = PhysicalSize,
            DpiScale = _dpiScale,
        });
    }

    private void HandleSeatEvent(uint opcode, WaylandBindings.WlArgument* args)
    {
        if (opcode != 0u)
        {
            return;
        }

        uint caps = args[0].U;
        if ((caps & WaylandProtocolTables.SeatCapabilityPointer) != 0 && _pointer == 0)
        {
            Span<WaylandBindings.WlArgument> ptrArgs = stackalloc WaylandBindings.WlArgument[1];
            ptrArgs[0].O = 0;
            _pointer = WaylandBindings.MarshalArgs(_seat, 0u, _tables.WlPointer, _seatVersion, 0u, ptrArgs);
            if (_pointer != 0)
            {
                AttachDispatcher(_pointer, TargetPointer);
                _cursorController = new WaylandCursorController(_compositor, _shm, _cursorShapeManager, _pointer);
            }
        }

        if ((caps & WaylandProtocolTables.SeatCapabilityKeyboard) != 0 && _keyboardProxy == 0)
        {
            Span<WaylandBindings.WlArgument> kbdArgs = stackalloc WaylandBindings.WlArgument[1];
            kbdArgs[0].O = 0;
            _keyboardProxy = WaylandBindings.MarshalArgs(_seat, 1u, _tables.WlKeyboard, _seatVersion, 0u, kbdArgs);
            if (_keyboardProxy != 0)
            {
                AttachDispatcher(_keyboardProxy, TargetKeyboard);
            }
        }
    }

    private void HandlePointerEvent(uint opcode, WaylandBindings.WlArgument* args)
    {
        switch (opcode)
        {
            case 0u: // enter(serial, surface, sx, sy)
                _lastPointerEnterSerial = args[0].U;
                _lastInputSerial = args[0].U;
                _pointerLogicalX = WaylandBindings.FixedToDouble(args[2].F);
                _pointerLogicalY = WaylandBindings.FixedToDouble(args[3].F);
                _cursorController?.OnPointerEnter(_lastPointerEnterSerial, _dpiScale);
                _cursorController?.SetCursor(_requestedCursor);
                break;

            case 1u: // leave(serial, surface)
                _primaryButtonHeld = false;
                break;

            case 2u: // motion(time, sx, sy)
                _pointerLogicalX = WaylandBindings.FixedToDouble(args[1].F);
                _pointerLogicalY = WaylandBindings.FixedToDouble(args[2].F);
                EnqueueEvent(new WindowEvent.PointerMove
                {
                    X = ScaleToPhysical(_pointerLogicalX),
                    Y = ScaleToPhysical(_pointerLogicalY),
                    PrimaryButtonHeld = _primaryButtonHeld,
                });
                break;

            case 3u: // button(serial, time, button, state)
                HandlePointerButton(args[0].U, args[2].U, args[3].U);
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

    private void HandlePointerButton(uint serial, uint linuxButton, uint state)
    {
        _lastInputSerial = serial;
        int button = linuxButton switch
        {
            WaylandProtocolTables.BtnLeft => 1,
            WaylandProtocolTables.BtnMiddle => 2,
            WaylandProtocolTables.BtnRight => 3,
            _ => 0,
        };

        if (button == 0)
        {
            return;
        }

        int physX = ScaleToPhysical(_pointerLogicalX);
        int physY = ScaleToPhysical(_pointerLogicalY);
        bool pressed = state == WaylandProtocolTables.ButtonStatePressed;

        if (button == 1 && pressed && !_useNativeFrame && _hitTestClassifier is { } hitTest)
        {
            WindowHitRegion region = hitTest(
                (int)Math.Round(_pointerLogicalX),
                (int)Math.Round(_pointerLogicalY),
                _logicalWidth,
                _logicalHeight);
            if (region == WindowHitRegion.Draggable)
            {
                StartInteractiveMove(serial);
                return;
            }

            uint resizeEdge = MapResizeEdge(region);
            if (resizeEdge != WaylandProtocolTables.XdgToplevelResizeEdgeNone)
            {
                StartInteractiveResize(serial, resizeEdge);
                return;
            }
        }

        if (button == 1)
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

            EnqueueEvent(new WindowEvent.PointerButtonDown
            {
                X = physX,
                Y = physY,
                Button = button,
                ClickCount = _clickCount,
                Modifiers = _keyboard.CurrentModifiers,
            });
        }
        else
        {
            EnqueueEvent(new WindowEvent.PointerButtonUp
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

        EnqueueEvent(new WindowEvent.PointerWheel
        {
            X = ScaleToPhysical(_pointerLogicalX),
            Y = ScaleToPhysical(_pointerLogicalY),
            DeltaY = dy,
            DeltaX = dx,
            Modifiers = _keyboard.CurrentModifiers,
        });
    }

    private void HandleKeyboardEvent(uint opcode, WaylandBindings.WlArgument* args)
    {
        switch (opcode)
        {
            case 0u: // keymap(format, fd, size)
                _keyboard.LoadKeymap(args[0].U, args[1].H, args[2].U);
                break;

            case 1u: // enter
                _lastInputSerial = args[0].U;
                break;

            case 2u: // leave
                _keyboard.ClearRepeat();
                break;

            case 3u: // key(serial, time, key, state)
                _lastInputSerial = args[0].U;
                uint scancode = args[2].U;
                if (args[3].U == WaylandProtocolTables.KeyStatePressed)
                {
                    _keyboard.TranslateKeyPress(scancode, out WindowKey key, out WindowKeyModifiers mods, out string? utf8Text);
                    if (key != WindowKey.Unknown)
                    {
                        EnqueueEvent(new WindowEvent.KeyDown { Key = key, Modifiers = mods, IsRepeat = false });
                    }

                    if (!string.IsNullOrEmpty(utf8Text))
                    {
                        EnqueueEvent(new WindowEvent.TextInput { Text = utf8Text });
                    }
                }
                else
                {
                    _keyboard.NotifyKeyRelease(scancode);
                }

                break;

            case 4u: // modifiers(serial, depressed, latched, locked, group)
                _keyboard.UpdateModifiers(args[1].U, args[2].U, args[3].U, args[4].U);
                break;

            case 5u: // repeat_info(rate, delay)
                _keyboard.SetRepeatInfo(args[0].I, args[1].I);
                break;
        }
    }

    private void FlushKeyboardRepeat()
    {
        long nowMs = Environment.TickCount64;
        while (_keyboard.TryPollRepeat(nowMs, out WindowKey key, out WindowKeyModifiers mods, out string? utf8Text))
        {
            if (key != WindowKey.Unknown)
            {
                EnqueueEvent(new WindowEvent.KeyDown { Key = key, Modifiers = mods, IsRepeat = true });
            }

            if (!string.IsNullOrEmpty(utf8Text))
            {
                EnqueueEvent(new WindowEvent.TextInput { Text = utf8Text });
            }
        }
    }

    private void StartInteractiveMove(uint serial)
    {
        if (_xdgToplevel == 0 || _seat == 0)
        {
            return;
        }

        Span<WaylandBindings.WlArgument> args = stackalloc WaylandBindings.WlArgument[2];
        args[0].O = _seat;
        args[1].U = serial;
        WaylandBindings.MarshalArgs(_xdgToplevel, 5u, null, _xdgWmBaseVersion, 0u, args);
        WaylandBindings.DisplayFlush(_display);
    }

    private void StartInteractiveResize(uint serial, uint edges)
    {
        if (_xdgToplevel == 0 || _seat == 0)
        {
            return;
        }

        Span<WaylandBindings.WlArgument> args = stackalloc WaylandBindings.WlArgument[3];
        args[0].O = _seat;
        args[1].U = serial;
        args[2].U = edges;
        WaylandBindings.MarshalArgs(_xdgToplevel, 6u, null, _xdgWmBaseVersion, 0u, args);
        WaylandBindings.DisplayFlush(_display);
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

    private int ScaleToPhysical(double logicalCoord)
        => (int)MathF.Round((float)(logicalCoord * _dpiScale));

    private void SendUtf8String(nint proxy, uint opcode, string value)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(value + "\0");
        fixed (byte* ptr = bytes)
        {
            Span<WaylandBindings.WlArgument> args = stackalloc WaylandBindings.WlArgument[1];
            args[0].S = ptr;
            WaylandBindings.MarshalArgs(proxy, opcode, null, WaylandBindings.ProxyGetVersion(proxy), 0u, args);
        }
    }

    private void DrainWakeFd()
    {
        int fd = Volatile.Read(ref _wakeFd);
        if (fd < 0)
        {
            return;
        }

        ulong value;
        while (LibcBindings.Read(fd, &value, (nuint)sizeof(ulong)) > 0)
        {
        }
    }

    private void EnqueueEvent(WindowEvent ev)
    {
        lock (_eventLock)
        {
            _events.Enqueue(ev);
        }
    }

    private bool TryDequeueEvent(out WindowEvent? windowEvent)
    {
        lock (_eventLock)
        {
            if (_events.Count > 0)
            {
                windowEvent = _events.Dequeue();
                return true;
            }
        }

        windowEvent = null;
        return false;
    }

    private static void DestroyProxy(ref nint proxy, uint releaseOpcode, bool hasDestructor)
    {
        if (proxy == 0)
        {
            return;
        }

        if (hasDestructor)
        {
            WaylandBindings.MarshalVoid(proxy, releaseOpcode, WaylandBindings.MarshalFlagDestroy);
        }
        else
        {
            WaylandBindings.ProxyDestroy(proxy);
        }

        proxy = 0;
    }
}
