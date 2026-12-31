using EscMark.Wayland.Abstractions.Windowing;

namespace EscMark.Wayland.Abstractions.Surface;

/// <summary>
/// Interactive desktop window or offscreen pixel surface exposing a 2D <see cref="ISurfaceCanvas"/>, input events, clipboard, and window chrome actions.
/// </summary>
public interface IWindowSurface : IDisposable
{
    /// <summary>Active 2D pixel canvas bound to the current backbuffer.</summary>
    ISurfaceCanvas Canvas { get; }

    /// <summary>Current logical window size in compositor points.</summary>
    SurfaceSize LogicalSize { get; }

    /// <summary>Current physical framebuffer size in pixels.</summary>
    SurfaceSize PhysicalSize { get; }

    /// <summary>Current logical-to-physical DPI scale factor.</summary>
    float DpiScale { get; }

    /// <summary>Human-readable backend identifier (for example <c>Linux (Wayland SHM)</c>).</summary>
    string BackendName { get; }

    /// <summary>Whether the window is currently maximized.</summary>
    bool IsMaximized { get; }

    /// <summary>
    /// Whether the compositor has not yet signaled readiness for the next frame via its frame pacing callback.
    /// Interactive event loops should coalesce input and defer redraws while this is <see langword="true"/>.
    /// </summary>
    bool IsFramePending { get; }

    /// <summary>
    /// Acquires a guaranteed-free backbuffer from the surface pool and binds <see cref="Canvas"/> to it before drawing a frame.
    /// </summary>
    void PrepareFrame();

    /// <summary>Registers a hit-test classifier used for borderless client-side window dragging and edge resizing.</summary>
    /// <param name="classifier">Classifier mapping logical pointer coordinates and window dimensions to a <see cref="WindowHitRegion"/>, or <see langword="null"/> to disable.</param>
    void SetHitTestClassifier(IWindowHitTestClassifier? classifier);

    /// <summary>Polls the next queued input or lifecycle event without blocking.</summary>
    /// <param name="windowEvent">Dequeued event when available.</param>
    bool TryPollEvent(out WindowEvent? windowEvent);

    /// <summary>Waits up to <paramref name="timeoutMs"/> milliseconds for an event or explicit <see cref="Wake"/> signal.</summary>
    /// <param name="timeoutMs">Maximum wait duration in milliseconds.</param>
    /// <param name="windowEvent">Dequeued event when available before timeout.</param>
    bool WaitEvent(int timeoutMs, out WindowEvent? windowEvent);

    /// <summary>Thread-safe wakeup signal that interrupts <see cref="WaitEvent"/> and enqueues a <see cref="WindowEvent.Wakeup"/> event.</summary>
    void Wake();

    /// <summary>Commits the rendered backbuffer and accumulated damage region to the compositor.</summary>
    void Present();

    /// <summary>Updates the window title displayed by the compositor or taskbar.</summary>
    /// <param name="title">New window title text.</param>
    void SetTitle(string title);

    /// <summary>Applies the requested pointer cursor shape.</summary>
    /// <param name="cursor">Desired cursor shape.</param>
    void SetCursor(SurfaceCursor cursor);

    /// <summary>Switches between compositor server-side decorations and borderless client-side chrome when supported.</summary>
    /// <param name="useNativeFrame"><see langword="true"/> for server-side window decorations; <see langword="false"/> for borderless chrome.</param>
    void SetNativeFrame(bool useNativeFrame);

    /// <summary>Minimizes the window.</summary>
    void Minimize();

    /// <summary>Toggles maximized window state.</summary>
    void ToggleMaximize();

    /// <summary>Places UTF-8 text on the system clipboard.</summary>
    /// <param name="text">Clipboard text to publish.</param>
    void SetClipboardText(string text);

    /// <summary>Reads UTF-8 text from the system clipboard, or returns <see langword="null"/> when unavailable.</summary>
    string? GetClipboardText();

    /// <summary>Reads PNG image bytes (<c>image/png</c>) from the system clipboard, or returns <see langword="null"/> when unavailable.</summary>
    byte[]? GetClipboardPng();
}
