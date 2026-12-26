namespace EscMark.Wayland.Abstractions.Windowing;

/// <summary>
/// Modifier keys held during a keyboard or pointer event.
/// </summary>
[Flags]
public enum WindowKeyModifiers : byte
{
    /// <summary>No modifier keys held.</summary>
    None = 0,

    /// <summary>Shift modifier key held.</summary>
    Shift = 1 << 0,

    /// <summary>Control modifier key held.</summary>
    Control = 1 << 1,

    /// <summary>Alt or Option modifier key held.</summary>
    Alt = 1 << 2,

    /// <summary>Super, Meta, or Logo modifier key held.</summary>
    Super = 1 << 3,
}
