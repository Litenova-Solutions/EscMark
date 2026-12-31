using EscMark.Wayland.Abstractions.Surface;

namespace EscMark.Wayland.Abstractions.Windowing;

/// <summary>
/// Closed union of window lifecycle and input events delivered by an <see cref="IWindowSurface"/>.
/// </summary>
public abstract class WindowEvent
{
    /// <summary>Initializes a window event instance.</summary>
    protected WindowEvent()
    {
    }

    /// <summary>Window logical dimensions, physical dimensions, or DPI scale changed.</summary>
    public sealed class Resized : WindowEvent
    {
        /// <summary>Updated logical window size in compositor points.</summary>
        public required SurfaceSize LogicalSize { get; init; }

        /// <summary>Updated physical framebuffer size in pixels.</summary>
        public required SurfaceSize PhysicalSize { get; init; }

        /// <summary>Updated logical-to-physical DPI scale factor.</summary>
        public required float DpiScale { get; init; }
    }

    /// <summary>Window surface became visible or requires a full redraw.</summary>
    public sealed class Exposed : WindowEvent
    {
    }

    /// <summary>User or compositor requested closing the window.</summary>
    public sealed class CloseRequested : WindowEvent
    {
    }

    /// <summary>Logical key pressed or repeated.</summary>
    public sealed class KeyDown : WindowEvent
    {
        /// <summary>Logical key identifier.</summary>
        public required WindowKey Key { get; init; }

        /// <summary>Modifier flags active during the press.</summary>
        public required WindowKeyModifiers Modifiers { get; init; }

        /// <summary>Whether this press came from keyboard auto-repeat.</summary>
        public bool IsRepeat { get; init; }
    }

    /// <summary>Committed UTF-16 text from keyboard or input method entry.</summary>
    public sealed class TextInput : WindowEvent
    {
        /// <summary>Committed text string.</summary>
        public required string Text { get; init; }
    }

    /// <summary>Pointer moved inside the surface in physical pixel coordinates.</summary>
    public sealed class PointerMove : WindowEvent
    {
        /// <summary>Physical X coordinate in pixels.</summary>
        public required int X { get; init; }

        /// <summary>Physical Y coordinate in pixels.</summary>
        public required int Y { get; init; }

        /// <summary>Whether the primary mouse button is currently held down.</summary>
        public required bool PrimaryButtonHeld { get; init; }
    }

    /// <summary>Pointer button pressed in physical pixel coordinates.</summary>
    public sealed class PointerButtonDown : WindowEvent
    {
        /// <summary>Physical X coordinate in pixels.</summary>
        public required int X { get; init; }

        /// <summary>Physical Y coordinate in pixels.</summary>
        public required int Y { get; init; }

        /// <summary>Logical pointer button pressed.</summary>
        public required PointerButton Button { get; init; }

        /// <summary>Consecutive multi-click count (1 = single, 2 = double, 3 = triple).</summary>
        public required int ClickCount { get; init; }

        /// <summary>Modifier flags held during the press.</summary>
        public required WindowKeyModifiers Modifiers { get; init; }
    }

    /// <summary>Pointer button released in physical pixel coordinates.</summary>
    public sealed class PointerButtonUp : WindowEvent
    {
        /// <summary>Physical X coordinate in pixels.</summary>
        public required int X { get; init; }

        /// <summary>Physical Y coordinate in pixels.</summary>
        public required int Y { get; init; }

        /// <summary>Logical pointer button released.</summary>
        public required PointerButton Button { get; init; }
    }

    /// <summary>Pointer wheel or touchpad scroll delta at physical pixel coordinates.</summary>
    public sealed class PointerWheel : WindowEvent
    {
        /// <summary>Physical X coordinate in pixels.</summary>
        public required int X { get; init; }

        /// <summary>Physical Y coordinate in pixels.</summary>
        public required int Y { get; init; }

        /// <summary>Vertical scroll delta in standard wheel ticks (positive = scroll up, negative = scroll down).</summary>
        public required float DeltaY { get; init; }

        /// <summary>Horizontal scroll delta in standard wheel ticks (positive = scroll right, negative = scroll left).</summary>
        public float DeltaX { get; init; }

        /// <summary>Modifier flags held during scrolling.</summary>
        public WindowKeyModifiers Modifiers { get; init; } = WindowKeyModifiers.None;
    }

    /// <summary>Explicit wakeup triggered by <see cref="IWindowSurface.Wake"/>.</summary>
    public sealed class Wakeup : WindowEvent
    {
    }

    /// <summary>One or more local files were dropped onto the window surface.</summary>
    public sealed class FilesDropped : WindowEvent
    {
        /// <summary>Local filesystem paths decoded from the drop URI list.</summary>
        public required IReadOnlyList<string> Paths { get; init; }
    }
}
