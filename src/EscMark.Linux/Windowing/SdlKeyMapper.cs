using EscMark.Linux.Abstractions;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Linux.Interop;

namespace EscMark.Linux.Windowing;

/// <summary>
/// Translates SDL2 keyboard symbols and modifier bitmasks into platform-independent <see cref="KeyCode"/> and <see cref="KeyModifiers"/>.
/// </summary>
internal sealed class SdlKeyMapper : IKeyMapper
{
    private const int SdlkEscape = 27;
    private const int SdlkReturn = 13;
    private const int SdlkKeypadEnter = 1073741912;
    private const int SdlkTab = 9;
    private const int SdlkBackspace = 8;
    private const int SdlkDelete = 127;
    private const int SdlkSpace = 32;
    private const int SdlkKeypadPlus = 1073741911;
    private const int SdlkKeypadMinus = 1073741910;
    private const int SdlkLeft = 1073741904;
    private const int SdlkRight = 1073741903;
    private const int SdlkUp = 1073741906;
    private const int SdlkDown = 1073741905;
    private const int SdlkHome = 1073741898;
    private const int SdlkEnd = 1073741901;
    private const int SdlkPageUp = 1073741899;
    private const int SdlkPageDown = 1073741902;

    /// <summary>Extracts normalized <see cref="KeyModifiers"/> from an SDL2 <c>SDL_Keymod</c> mask.</summary>
    /// <param name="sdlMod">Raw SDL2 modifier bitmask.</param>
    public KeyModifiers MapModifiers(ushort sdlMod)
    {
        KeyModifiers mods = KeyModifiers.None;
        if ((sdlMod & (SdlBindings.KmodLShift | SdlBindings.KmodRShift)) != 0)
        {
            mods |= KeyModifiers.Shift;
        }

        if ((sdlMod & (SdlBindings.KmodLCtrl | SdlBindings.KmodRCtrl)) != 0)
        {
            mods |= KeyModifiers.Control;
        }

        if ((sdlMod & (SdlBindings.KmodLAlt | SdlBindings.KmodRAlt)) != 0)
        {
            mods |= KeyModifiers.Alt;
        }

        return mods;
    }

    /// <summary>Maps an SDL2 <c>SDL_Keycode</c> and modifier flags to a logical <see cref="KeyCode"/>.</summary>
    /// <param name="sdlKeySym">Raw SDL2 key symbol.</param>
    /// <param name="modifiers">Normalized active modifier keys.</param>
    public KeyCode MapKey(int sdlKeySym, KeyModifiers modifiers)
    {
        bool shift = modifiers.HasFlag(KeyModifiers.Shift);

        return sdlKeySym switch
        {
            SdlkEscape => KeyCode.Escape,
            SdlkReturn or SdlkKeypadEnter => KeyCode.Enter,
            SdlkTab => KeyCode.Tab,
            SdlkBackspace => KeyCode.Backspace,
            SdlkDelete => KeyCode.Delete,
            SdlkSpace => KeyCode.Space,
            '/' => shift ? KeyCode.Question : KeyCode.Slash,
            '?' => KeyCode.Question,
            ';' when shift => KeyCode.Colon,
            ':' => KeyCode.Colon,
            '[' => KeyCode.LeftBracket,
            ']' => KeyCode.RightBracket,
            '=' or '+' or SdlkKeypadPlus => KeyCode.Plus,
            '-' or SdlkKeypadMinus => KeyCode.Minus,
            '0' => KeyCode.Digit0,
            '1' => KeyCode.Digit1,
            '2' => KeyCode.Digit2,
            '3' => KeyCode.Digit3,
            '4' => KeyCode.Digit4,
            '5' => KeyCode.Digit5,
            '6' => KeyCode.Digit6,
            '7' => KeyCode.Digit7,
            '8' => KeyCode.Digit8,
            '9' => KeyCode.Digit9,
            'a' => KeyCode.A,
            'b' => KeyCode.B,
            'c' => KeyCode.C,
            'd' => KeyCode.D,
            'e' => KeyCode.E,
            'f' => KeyCode.F,
            'g' => KeyCode.G,
            'h' => KeyCode.H,
            'i' => KeyCode.I,
            'j' => KeyCode.J,
            'k' => KeyCode.K,
            'l' => KeyCode.L,
            'm' => KeyCode.M,
            'n' => KeyCode.N,
            'o' => KeyCode.O,
            'p' => KeyCode.P,
            'q' => KeyCode.Q,
            'r' => KeyCode.R,
            's' => KeyCode.S,
            't' => KeyCode.T,
            'u' => KeyCode.U,
            'v' => KeyCode.V,
            'w' => KeyCode.W,
            'x' => KeyCode.X,
            'y' => KeyCode.Y,
            'z' => KeyCode.Z,
            SdlkLeft => KeyCode.Left,
            SdlkRight => KeyCode.Right,
            SdlkUp => KeyCode.Up,
            SdlkDown => KeyCode.Down,
            SdlkHome => KeyCode.Home,
            SdlkEnd => KeyCode.End,
            SdlkPageUp => KeyCode.PageUp,
            SdlkPageDown => KeyCode.PageDown,
            _ => KeyCode.Unknown,
        };
    }
}
