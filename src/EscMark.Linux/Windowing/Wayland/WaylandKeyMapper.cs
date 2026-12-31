using EscMark.Workbench.Abstractions.Input;
using EscMark.Wayland.Abstractions.Surface;
using EscMark.Wayland.Abstractions.Windowing;

namespace EscMark.Linux.Windowing.Wayland;

/// <summary>
/// Translates <see cref="EscMark.Wayland"/> key, modifier, cursor, and hit-test enums into EscMark workbench types.
/// </summary>
internal sealed class WaylandKeyMapper
{
    /// <summary>Maps a <see cref="WindowKeyModifiers"/> mask to <see cref="KeyModifiers"/>.</summary>
    public KeyModifiers MapModifiers(WindowKeyModifiers modifiers)
    {
        KeyModifiers result = KeyModifiers.None;
        if (modifiers.HasFlag(WindowKeyModifiers.Shift))
        {
            result |= KeyModifiers.Shift;
        }

        if (modifiers.HasFlag(WindowKeyModifiers.Control))
        {
            result |= KeyModifiers.Control;
        }

        if (modifiers.HasFlag(WindowKeyModifiers.Alt))
        {
            result |= KeyModifiers.Alt;
        }

        return result;
    }

    /// <summary>Maps a <see cref="WindowKey"/> to EscMark's <see cref="KeyCode"/>.</summary>
    public KeyCode MapKey(WindowKey key) => key switch
    {
        WindowKey.Escape => KeyCode.Escape,
        WindowKey.Enter => KeyCode.Enter,
        WindowKey.Tab => KeyCode.Tab,
        WindowKey.Backspace => KeyCode.Backspace,
        WindowKey.Delete => KeyCode.Delete,
        WindowKey.Left => KeyCode.Left,
        WindowKey.Right => KeyCode.Right,
        WindowKey.Up => KeyCode.Up,
        WindowKey.Down => KeyCode.Down,
        WindowKey.Home => KeyCode.Home,
        WindowKey.End => KeyCode.End,
        WindowKey.PageUp => KeyCode.PageUp,
        WindowKey.PageDown => KeyCode.PageDown,
        WindowKey.Space => KeyCode.Space,
        WindowKey.Slash => KeyCode.Slash,
        WindowKey.Colon => KeyCode.Colon,
        WindowKey.Question => KeyCode.Question,
        WindowKey.LeftBracket => KeyCode.LeftBracket,
        WindowKey.RightBracket => KeyCode.RightBracket,
        WindowKey.Plus => KeyCode.Plus,
        WindowKey.Minus => KeyCode.Minus,
        WindowKey.Digit0 => KeyCode.Digit0,
        WindowKey.Digit1 => KeyCode.Digit1,
        WindowKey.Digit2 => KeyCode.Digit2,
        WindowKey.Digit3 => KeyCode.Digit3,
        WindowKey.Digit4 => KeyCode.Digit4,
        WindowKey.Digit5 => KeyCode.Digit5,
        WindowKey.Digit6 => KeyCode.Digit6,
        WindowKey.Digit7 => KeyCode.Digit7,
        WindowKey.Digit8 => KeyCode.Digit8,
        WindowKey.Digit9 => KeyCode.Digit9,
        WindowKey.A => KeyCode.A,
        WindowKey.B => KeyCode.B,
        WindowKey.C => KeyCode.C,
        WindowKey.D => KeyCode.D,
        WindowKey.E => KeyCode.E,
        WindowKey.F => KeyCode.F,
        WindowKey.G => KeyCode.G,
        WindowKey.H => KeyCode.H,
        WindowKey.I => KeyCode.I,
        WindowKey.J => KeyCode.J,
        WindowKey.K => KeyCode.K,
        WindowKey.L => KeyCode.L,
        WindowKey.M => KeyCode.M,
        WindowKey.N => KeyCode.N,
        WindowKey.O => KeyCode.O,
        WindowKey.P => KeyCode.P,
        WindowKey.Q => KeyCode.Q,
        WindowKey.R => KeyCode.R,
        WindowKey.S => KeyCode.S,
        WindowKey.T => KeyCode.T,
        WindowKey.U => KeyCode.U,
        WindowKey.V => KeyCode.V,
        WindowKey.W => KeyCode.W,
        WindowKey.X => KeyCode.X,
        WindowKey.Y => KeyCode.Y,
        WindowKey.Z => KeyCode.Z,
        _ => KeyCode.Unknown,
    };

    /// <summary>Maps an EscMark <see cref="PointerCursor"/> to a <see cref="SurfaceCursor"/>.</summary>
    public SurfaceCursor MapCursor(PointerCursor cursor) => cursor switch
    {
        PointerCursor.TextBeam => SurfaceCursor.IBeam,
        PointerCursor.Hand => SurfaceCursor.Hand,
        PointerCursor.ResizeHorizontal => SurfaceCursor.ResizeHorizontal,
        PointerCursor.ResizeVertical => SurfaceCursor.ResizeVertical,
        _ => SurfaceCursor.Arrow,
    };

    /// <summary>Maps a borderless <see cref="WindowHitZone"/> to a <see cref="WindowHitRegion"/>.</summary>
    public WindowHitRegion MapHitZone(WindowHitZone zone) => zone switch
    {
        WindowHitZone.Draggable => WindowHitRegion.Draggable,
        WindowHitZone.ResizeTopLeft => WindowHitRegion.ResizeTopLeft,
        WindowHitZone.ResizeTop => WindowHitRegion.ResizeTop,
        WindowHitZone.ResizeTopRight => WindowHitRegion.ResizeTopRight,
        WindowHitZone.ResizeRight => WindowHitRegion.ResizeRight,
        WindowHitZone.ResizeBottomRight => WindowHitRegion.ResizeBottomRight,
        WindowHitZone.ResizeBottom => WindowHitRegion.ResizeBottom,
        WindowHitZone.ResizeBottomLeft => WindowHitRegion.ResizeBottomLeft,
        WindowHitZone.ResizeLeft => WindowHitRegion.ResizeLeft,
        _ => WindowHitRegion.Normal,
    };

    /// <summary>Maps a borderless edge resize <see cref="WindowHitZone"/> to the corresponding edge cursor, or <see langword="null"/>.</summary>
    public SurfaceCursor? MapEdgeCursor(WindowHitZone zone) => zone switch
    {
        WindowHitZone.ResizeLeft or WindowHitZone.ResizeRight => SurfaceCursor.ResizeHorizontal,
        WindowHitZone.ResizeTop or WindowHitZone.ResizeBottom => SurfaceCursor.ResizeVertical,
        WindowHitZone.ResizeTopLeft or WindowHitZone.ResizeBottomRight => SurfaceCursor.ResizeTopLeftBottomRight,
        WindowHitZone.ResizeTopRight or WindowHitZone.ResizeBottomLeft => SurfaceCursor.ResizeTopRightBottomLeft,
        _ => null,
    };
}
