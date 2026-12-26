using EscMark.Wayland.Abstractions.Windowing;

namespace EscMark.Wayland.Input;

/// <summary>
/// Maps raw <c>libxkbcommon</c> keysyms to platform-independent <see cref="WindowKey"/> values.
/// </summary>
internal sealed class XkbKeysymMap
{
    public WindowKey Map(uint keysym)
    {
        if (keysym >= 0x61u && keysym <= 0x7Au)
        {
            return (WindowKey)((int)WindowKey.A + (int)(keysym - 0x61u));
        }

        if (keysym >= 0x41u && keysym <= 0x5Au)
        {
            return (WindowKey)((int)WindowKey.A + (int)(keysym - 0x41u));
        }

        if (keysym >= 0x30u && keysym <= 0x39u)
        {
            return (WindowKey)((int)WindowKey.Digit0 + (int)(keysym - 0x30u));
        }

        if (keysym >= 0xFFB0u && keysym <= 0xFFB9u)
        {
            return (WindowKey)((int)WindowKey.Digit0 + (int)(keysym - 0xFFB0u));
        }

        if (keysym >= 0xFFBEu && keysym <= 0xFFC9u)
        {
            return (WindowKey)((int)WindowKey.F1 + (int)(keysym - 0xFFBEu));
        }

        return keysym switch
        {
            0xFF1B => WindowKey.Escape,
            0xFF0D or 0xFF8D => WindowKey.Enter,
            0xFF09 or 0xFE20 => WindowKey.Tab,
            0xFF08 => WindowKey.Backspace,
            0xFFFF => WindowKey.Delete,
            0xFF51 => WindowKey.Left,
            0xFF52 => WindowKey.Up,
            0xFF53 => WindowKey.Right,
            0xFF54 => WindowKey.Down,
            0xFF50 => WindowKey.Home,
            0xFF57 => WindowKey.End,
            0xFF55 => WindowKey.PageUp,
            0xFF56 => WindowKey.PageDown,
            0x0020 => WindowKey.Space,
            0x2F => WindowKey.Slash,
            0x3A => WindowKey.Colon,
            0x3F => WindowKey.Question,
            0x5B => WindowKey.LeftBracket,
            0x5D => WindowKey.RightBracket,
            0x2B or 0x3D or 0xFFAB => WindowKey.Plus,
            0x2D or 0x5F or 0xFFAD => WindowKey.Minus,
            _ => WindowKey.Unknown,
        };
    }

    public bool IsModifierKeysym(uint keysym)
        => keysym >= 0xFFE1u && keysym <= 0xFFEEu;
}
