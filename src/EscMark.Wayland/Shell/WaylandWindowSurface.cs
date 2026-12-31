using EscMark.Wayland.Abstractions.Surface;
using EscMark.Wayland.Abstractions.Windowing;
using EscMark.Wayland.Clipboard;
using EscMark.Wayland.Connection;
using EscMark.Wayland.Input;
using EscMark.Wayland.Interop;
using EscMark.Wayland.Raster;

namespace EscMark.Wayland.Shell;

/// <summary>
/// Thin <see cref="IWindowSurface"/> facade composing Wayland display connection, globals, <c>xdg-shell</c> window, scale controller, frame pacer, seat input, clipboard, and SIMD canvas.
/// </summary>
internal sealed class WaylandWindowSurface : IWindowSurface, IPointerWindowHost
{
    private readonly WaylandEventQueue _events = new();
    private readonly SimdFramebufferCanvas _canvas = new();
    private readonly WaylandConnection _connection;
    private readonly WaylandGlobals _globals;
    private readonly XdgShellWindow _shellWindow;
    private readonly SurfaceScaleController _scaleController;
    private readonly WaylandSeat _seat;
    private readonly WaylandClipboard? _clipboard;
    private readonly FramePacer _framePacer;
    private bool _disposed;

    public WaylandWindowSurface(WindowOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        WaylandProtocolTables tables = WaylandProtocolTables.Instance;

        _connection = new WaylandConnection();
        try
        {
            _globals = new WaylandGlobals(_connection, tables);
            _shellWindow = new XdgShellWindow(_connection, _globals, tables, _events, options, OnShellConfigured);
            _scaleController = new SurfaceScaleController(_globals, tables, _shellWindow.Surface, options.InitialDpiScale, OnDpiScaleChanged);
            _framePacer = new FramePacer(_connection, _globals, tables, _events, _canvas, _shellWindow.Surface);
            _seat = new WaylandSeat(_globals, _events, this);
            if (_globals.Seat != 0 && _globals.DataDeviceManager != 0)
            {
                _clipboard = new WaylandClipboard(
                    _connection.Display,
                    _globals.DataDeviceManager,
                    _globals.Seat,
                    paths => _events.Enqueue(new WindowEvent.FilesDropped { Paths = paths }));
            }

            _shellWindow.CommitInitialEmptySurface();
            ReallocateBackbuffer();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public ISurfaceCanvas Canvas => _canvas;

    public SurfaceSize LogicalSize => _shellWindow.LogicalSize;

    public SurfaceSize PhysicalSize => _framePacer.PhysicalSize;

    public float DpiScale => _scaleController.DpiScale;

    public string BackendName => "Linux (Wayland SHM)";

    public bool IsMaximized => _shellWindow.IsMaximized;

    public bool IsFramePending => _framePacer.IsFramePending;

    bool IPointerWindowHost.UseNativeFrame => _shellWindow.UseNativeFrame;

    public void PrepareFrame()
    {
        if (!_disposed)
        {
            _framePacer.PrepareFrame();
        }
    }

    public void SetHitTestClassifier(IWindowHitTestClassifier? classifier)
        => _seat.SetHitTestClassifier(classifier);

    public bool TryPollEvent(out WindowEvent? windowEvent)
    {
        if (!_disposed)
        {
            _connection.DispatchPending();
            _seat.FlushRepeats();
        }

        return _events.TryDequeue(out windowEvent);
    }

    public bool WaitEvent(int timeoutMs, out WindowEvent? windowEvent)
    {
        if (TryPollEvent(out windowEvent))
        {
            return true;
        }

        if (_disposed)
        {
            windowEvent = null;
            return false;
        }

        return _connection.WaitEvent(
            timeoutMs,
            _events,
            () => _seat.GetRepeatWaitMs(Environment.TickCount64),
            _seat.FlushRepeats,
            out windowEvent);
    }

    public void Wake() => _connection.Wake();

    public void Present()
    {
        if (!_disposed)
        {
            _framePacer.CommitFrame(LogicalSize, () => _scaleController.ApplyViewportOrScale(LogicalSize));
        }
    }

    public void SetTitle(string title) => _shellWindow.SetTitle(title ?? string.Empty);

    public void SetCursor(SurfaceCursor cursor)
    {
        if (_disposed)
        {
            return;
        }

        if (_seat.SetCursor(cursor))
        {
            _connection.Flush();
        }
    }

    public void SetNativeFrame(bool useNativeFrame) => _shellWindow.SetNativeFrame(useNativeFrame);

    public void Minimize() => _shellWindow.Minimize();

    public void ToggleMaximize() => _shellWindow.ToggleMaximize();

    public void SetClipboardText(string text)
    {
        if (!_disposed && _clipboard is not null)
        {
            _clipboard.SetText(text ?? string.Empty, _seat.LastInputSerial);
        }
    }

    public string? GetClipboardText()
        => !_disposed ? _clipboard?.GetText() : null;

    public byte[]? GetClipboardPng()
        => !_disposed ? _clipboard?.GetImagePng() : null;

    void IPointerWindowHost.StartInteractiveMove(uint serial)
        => _shellWindow.StartInteractiveMove(serial);

    void IPointerWindowHost.StartInteractiveResize(uint serial, WindowHitRegion region)
        => _shellWindow.StartInteractiveResize(serial, region);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _canvas.Dispose();
        _seat?.Dispose();
        _clipboard?.Dispose();
        _framePacer?.Dispose();
        _scaleController?.Dispose();
        _shellWindow?.Dispose();
        _globals?.Dispose();
        _connection?.Dispose();
    }

    private void OnShellConfigured(bool sizeChanged)
    {
        SurfaceSize nextPhysical = _scaleController.ComputePhysicalSize(LogicalSize);
        if (sizeChanged || nextPhysical != _framePacer.PhysicalSize)
        {
            ReallocateBackbuffer();
            EmitResizedEvent();
        }
        else
        {
            _events.Enqueue(new WindowEvent.Exposed());
        }
    }

    private void OnDpiScaleChanged(float _)
    {
        if (_shellWindow.InitialConfigured)
        {
            ReallocateBackbuffer();
            EmitResizedEvent();
        }
    }

    private void ReallocateBackbuffer()
    {
        SurfaceSize physical = _scaleController.ComputePhysicalSize(LogicalSize);
        _framePacer.Reallocate(physical);
        _scaleController.UpdateOpaqueRegion(LogicalSize);
    }

    private void EmitResizedEvent()
    {
        _events.Enqueue(new WindowEvent.Resized
        {
            LogicalSize = LogicalSize,
            PhysicalSize = PhysicalSize,
            DpiScale = DpiScale,
        });
    }
}
