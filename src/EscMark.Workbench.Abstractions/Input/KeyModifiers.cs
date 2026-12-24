namespace EscMark.Workbench.Abstractions.Input;

/// <summary>
/// Modifier keys held during a keyboard or mouse event.
/// </summary>
[Flags]
public enum KeyModifiers : byte
{
    /// <summary>No modifier keys held.</summary>
    None = 0,

    /// <summary>Shift key held.</summary>
    Shift = 1 << 0,

    /// <summary>Control key held.</summary>
    Control = 1 << 1,

    /// <summary>Alt / Option key held.</summary>
    Alt = 1 << 2,
}
