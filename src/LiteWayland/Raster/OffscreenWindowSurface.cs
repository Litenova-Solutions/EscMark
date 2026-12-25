using LiteWayland.Abstractions.Surface;
using LiteWayland.Abstractions.Windowing;

namespace LiteWayland.Raster;

/// <summary>
/// In-memory window surface backed by a managed BGRA pixel array and a
/// <see cref="SimdFramebufferCanvas"/>. Window chrome, clipboard, and cursor operations
/// are kept in memory, and input events flow through a thread-safe queue.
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
    private Func<int, int, int, int, WindowHitRegion>? _hitTestClassifier;
    private bool _disposed;

    /// <summary>Creates an offscreen surface with a managed framebuffer of the given physical size.</summary>
    /// <param name="width">Physical framebuffer width in pixels.</param>
    /// <param name="height">Physical framebuffer height in pixels.</param>
    /// <param name="dpiScale">Logical-to-physical scale factor. Values at or below 0.1 fall back to 1.0.</param>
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

    /// <summary>Active 2D pixel canvas bound to the managed backbuffer.</summary>
    public ISurfaceCanvas Canvas => _canvas;

    /// <summary>Logical window size in compositor points derived from the DPI scale.</summary>
    public SurfaceSize LogicalSize { get; }

    /// <summary>Physical framebuffer size in pixels.</summary>
    public SurfaceSize PhysicalSize { get; }

    /// <summary>Logical-to-physical DPI scale factor.</summary>
    public float DpiScale { get; }

    /// <summary>Human-readable backend identifier for this surface.</summary>
    public string BackendName => "Linux (Offscreen SIMD)";

    /// <summary>Whether the window is currently maximized.</summary>
    public bool IsMaximized { get; private set; }

    /// <inheritdoc />
    public bool IsFramePending => false;

    /// <inheritdoc />
    public void PrepareFrame()
    {
    }

    /// <summary>Current window title text.</summary>
    internal string Title => _title;

    /// <summary>Managed BGRA backbuffer owned by this surface.</summary>
    internal uint[] BackbufferPixels => _pixels;

    /// <summary>Most recently requested cursor shape.</summary>
    internal SurfaceCursor Cursor => _cursor;

    /// <summary>Most recently requested native frame preference.</summary>
    internal bool UseNativeFrame => _useNativeFrame;

    /// <summary>Registered hit-test classifier, or null when disabled.</summary>
    internal Func<int, int, int, int, WindowHitRegion>? HitTestClassifier => _hitTestClassifier;

    /// <summary>Registers a hit-test classifier, or disables it when null. Stored for parity with composited surfaces.</summary>
    /// <param name="classifier">Callback classifying logical coordinates into a hit region, or null to disable.</param>
    public void SetHitTestClassifier(Func<int, int, int, int, WindowHitRegion>? classifier)
    {
        _hitTestClassifier = classifier;
    }

    /// <summary>Polls the next queued event without blocking.</summary>
    /// <param name="windowEvent">Dequeued event when available.</param>
    /// <returns><see langword="true"/> when an event was available.</returns>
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

    /// <summary>Waits up to a timeout for a queued event or an explicit Wake signal. A negative timeout waits indefinitely.</summary>
    /// <param name="timeoutMs">Maximum wait duration in milliseconds. Zero polls without waiting.</param>
    /// <param name="windowEvent">Dequeued event when available before the timeout expires.</param>
    /// <returns><see langword="true"/> when an event was dequeued.</returns>
    public bool WaitEvent(int timeoutMs, out WindowEvent? windowEvent)
    {
        windowEvent = null;
        if (_disposed)
        {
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

    /// <summary>Enqueues a Wakeup event and signals any thread blocked in WaitEvent.</summary>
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

    /// <summary>Enqueues an event and signals any thread blocked in WaitEvent.</summary>
    /// <param name="windowEvent">Event to queue.</param>
    internal void EnqueueEvent(WindowEvent windowEvent)
    {
        ArgumentNullException.ThrowIfNull(windowEvent);
        if (_disposed)
        {
            return;
        }

        lock (_eventLock)
        {
            _eventQueue.Enqueue(windowEvent);
        }

        _wakeSignal.Set();
    }

    /// <summary>Commits nothing. The offscreen backbuffer is already committed by virtue of being shared memory.</summary>
    public void Present()
    {
    }

    /// <summary>Stores the window title text in memory.</summary>
    /// <param name="title">New window title text.</param>
    public void SetTitle(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        _title = title;
    }

    /// <summary>Stores the requested cursor shape in memory.</summary>
    /// <param name="cursor">Desired cursor shape.</param>
    public void SetCursor(SurfaceCursor cursor)
    {
        _cursor = cursor;
    }

    /// <summary>Stores the native frame preference in memory. The classifier and flag have no compositor effect offscreen.</summary>
    /// <param name="useNativeFrame">True for server-side decorations, false for borderless chrome.</param>
    public void SetNativeFrame(bool useNativeFrame)
    {
        _useNativeFrame = useNativeFrame;
    }

    /// <summary>No-op. An offscreen surface has no compositor window to minimize.</summary>
    public void Minimize()
    {
    }

    /// <summary>Toggles the maximized flag in memory.</summary>
    public void ToggleMaximize()
    {
        IsMaximized = !IsMaximized;
    }

    /// <summary>Stores clipboard text in memory.</summary>
    /// <param name="text">Clipboard text to publish.</param>
    public void SetClipboardText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        _clipboardText = text;
    }

    /// <summary>Returns stored clipboard text, or null when no text was ever set.</summary>
    /// <returns>Clipboard text or null when unavailable.</returns>
    public string? GetClipboardText()
        => _clipboardText;

    /// <summary>Disposes the canvas and the wake signal. Queued events are abandoned.</summary>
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
