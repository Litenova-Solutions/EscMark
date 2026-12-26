namespace EscMark.Wayland.Abstractions.Windowing;

/// <summary>
/// Logical pointer mouse button identifier.
/// </summary>
public enum PointerButton : byte
{
    /// <summary>Primary (left) pointer button.</summary>
    Primary = 1,

    /// <summary>Middle (wheel) pointer button.</summary>
    Middle = 2,

    /// <summary>Secondary (right) pointer button.</summary>
    Secondary = 3,

    /// <summary>Browser/navigation back side button (X1).</summary>
    Back = 4,

    /// <summary>Browser/navigation forward side button (X2).</summary>
    Forward = 5,
}
