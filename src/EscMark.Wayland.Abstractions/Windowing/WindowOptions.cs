namespace EscMark.Wayland.Abstractions.Windowing;

/// <summary>
/// Creation parameters for a desktop Wayland window surface.
/// </summary>
public sealed class WindowOptions
{
    /// <summary>Initial window title displayed by the compositor or taskbar.</summary>
    public required string Title { get; init; }

    /// <summary>Desktop application identifier (matches <c>.desktop</c> file basename on Wayland).</summary>
    public required string AppId { get; init; }

    /// <summary>Initial logical window width in compositor points.</summary>
    public required int LogicalWidth { get; init; }

    /// <summary>Initial logical window height in compositor points.</summary>
    public required int LogicalHeight { get; init; }

    /// <summary>Minimum logical window width in compositor points.</summary>
    public int MinWidth { get; init; } = 320;

    /// <summary>Minimum logical window height in compositor points.</summary>
    public int MinHeight { get; init; } = 240;

    /// <summary>
    /// Requests server-side compositor window decorations when <see langword="true"/>,
    /// or borderless client-side chrome when <see langword="false"/>.
    /// </summary>
    public bool UseNativeFrame { get; init; } = true;

    /// <summary>Fallback DPI scale used before the compositor reports fractional or integer scale.</summary>
    public float InitialDpiScale { get; init; } = 1.0f;
}
