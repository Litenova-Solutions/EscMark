using EscMark.Wayland.Abstractions.Surface;
using EscMark.Wayland.Abstractions.Windowing;

namespace EscMark.Wayland.Raster;

/// <summary>
/// In-memory window surface backed by a managed BGRA pixel array and a <see cref="SimdFramebufferCanvas"/>.
/// </summary>
internal sealed class OffscreenWindowSurface : IWindowSurface
{
    private readonly SimdFramebufferCanvas _canvas;
    private readonly uint[] _pixels;
    private readonly Queue<WindowEvent> _eventQueue = new();
    private readonly Lock _eventLock = new();
    private readonly ManualResetEventSlim _wakeSignal = new(false);

    private string _title = string.Empty;
    private string? _clipboardText;
    private SurfaceCursor _cursor;
    private bool _useNativeFrame = true;
    private IWindowHitTestClassifier? _hitTestClassifier;
    private bool _disposed;

    public OffscreenWindowSurface(int width, int height, float dpiScale)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width, nameof(width));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height, nameof(height));

        float scale = dpiScale > 0.1f ? dpiScale : 1.0f;
        DpiScale = scale;
        PhysicalSize = new SurfaceSize(width, height);
        LogicalSize = new SurfaceSize(
            Math.Max(1, (int)MathF.Round(width / scale)),
            Math.Max(1, (int)MathF.Round(height / scale)));

        _pixels = new uint[width * height];
        _canvas = new SimdFramebufferCanvas();
        _canvas.BindManagedBuffer(_pixels, width, height);
    }

    public ISurfaceCanvas Canvas => _canvas;

    public SurfaceSize LogicalSize { get; }

    public SurfaceSize PhysicalSize { get; }

    public float DpiScale { get; }

    public string BackendName => "Linux (Offscreen SIMD)";

    public bool IsMaximized { get; private set; }

    public bool IsFramePending => false;

    internal string Title => _title;

    internal SurfaceCursor Cursor => _cursor;

    internal bool UseNativeFrame => _useNativeFrame;

    internal IWindowHitTestClassifier? HitTestClassifier => _hitTestClassifier;

    public void PrepareFrame()
    {
    }

    public void SetHitTestClassifier(IWindowHitTestClassifier? classifier)
        => _hitTestClassifier = classifier;

    public bool TryPollEvent(out WindowEvent? windowEvent)
    {
        if (_disposed)
        {
            windowEvent = null;
            return false;
        }

        lock (_eventLock)
        {
            if (_eventQueue.Count > 0)
            {
                windowEvent = _eventQueue.Dequeue();
                return true;
            }
        }

        windowEvent = null;
        return false;
    }

    public bool WaitEvent(int timeoutMs, out WindowEvent? windowEvent)
    {
        windowEvent = null;
        if (_disposed)
        {
            return false;
        }

        if (TryPollEvent(out windowEvent))
        {
            return true;
        }

        if (timeoutMs == 0)
        {
            return false;
        }

        bool signaled = timeoutMs < 0
            ? _wakeSignal.Wait(Timeout.Infinite)
            : _wakeSignal.Wait(timeoutMs);

        if (signaled)
        {
            _wakeSignal.Reset();
        }

        return TryPollEvent(out windowEvent);
    }

    public void Wake()
    {
        if (_disposed)
        {
            return;
        }

        lock (_eventLock)
        {
            _eventQueue.Enqueue(new WindowEvent.Wakeup());
        }

        _wakeSignal.Set();
    }

    public void Present()
    {
    }

    public void SetTitle(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        _title = title;
    }

    public void SetCursor(SurfaceCursor cursor)
        => _cursor = cursor;

    public void SetNativeFrame(bool useNativeFrame)
        => _useNativeFrame = useNativeFrame;

    public void Minimize()
    {
    }

    public void ToggleMaximize()
        => IsMaximized = !IsMaximized;

    public void SetClipboardText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        _clipboardText = text;
    }

    public string? GetClipboardText()
        => _clipboardText;

    public byte[]? GetClipboardPng()
        => null;

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        GC.SuppressFinalize(this);
        _disposed = true;
        _canvas.Dispose();
        _wakeSignal.Dispose();
    }
}
