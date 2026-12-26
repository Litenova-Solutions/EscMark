namespace EscMark.Wayland.Abstractions.Windowing;

/// <summary>
/// Platform-independent logical keyboard keys translated from compositor keysyms.
/// </summary>
public enum WindowKey : byte
{
    /// <summary>Unmapped or unrecognized key.</summary>
    Unknown = 0,

    /// <summary>Escape key.</summary>
    Escape,

    /// <summary>Return or Enter key.</summary>
    Enter,

    /// <summary>Tab key.</summary>
    Tab,

    /// <summary>Backspace key.</summary>
    Backspace,

    /// <summary>Forward delete key.</summary>
    Delete,

    /// <summary>Left arrow key.</summary>
    Left,

    /// <summary>Right arrow key.</summary>
    Right,

    /// <summary>Up arrow key.</summary>
    Up,

    /// <summary>Down arrow key.</summary>
    Down,

    /// <summary>Home key.</summary>
    Home,

    /// <summary>End key.</summary>
    End,

    /// <summary>Page Up key.</summary>
    PageUp,

    /// <summary>Page Down key.</summary>
    PageDown,

    /// <summary>Space bar.</summary>
    Space,

    /// <summary>Forward slash (<c>/</c>).</summary>
    Slash,

    /// <summary>Colon (<c>:</c>).</summary>
    Colon,

    /// <summary>Question mark (<c>?</c>).</summary>
    Question,

    /// <summary>Left square bracket (<c>[</c>).</summary>
    LeftBracket,

    /// <summary>Right square bracket (<c>]</c>).</summary>
    RightBracket,

    /// <summary>Plus or equals key.</summary>
    Plus,

    /// <summary>Minus or underscore key.</summary>
    Minus,

    /// <summary>Digit 0 key.</summary>
    Digit0,

    /// <summary>Digit 1 key.</summary>
    Digit1,

    /// <summary>Digit 2 key.</summary>
    Digit2,

    /// <summary>Digit 3 key.</summary>
    Digit3,

    /// <summary>Digit 4 key.</summary>
    Digit4,

    /// <summary>Digit 5 key.</summary>
    Digit5,

    /// <summary>Digit 6 key.</summary>
    Digit6,

    /// <summary>Digit 7 key.</summary>
    Digit7,

    /// <summary>Digit 8 key.</summary>
    Digit8,

    /// <summary>Digit 9 key.</summary>
    Digit9,

    /// <summary>Letter A.</summary>
    A,

    /// <summary>Letter B.</summary>
    B,

    /// <summary>Letter C.</summary>
    C,

    /// <summary>Letter D.</summary>
    D,

    /// <summary>Letter E.</summary>
    E,

    /// <summary>Letter F.</summary>
    F,

    /// <summary>Letter G.</summary>
    G,

    /// <summary>Letter H.</summary>
    H,

    /// <summary>Letter I.</summary>
    I,

    /// <summary>Letter J.</summary>
    J,

    /// <summary>Letter K.</summary>
    K,

    /// <summary>Letter L.</summary>
    L,

    /// <summary>Letter M.</summary>
    M,

    /// <summary>Letter N.</summary>
    N,

    /// <summary>Letter O.</summary>
    O,

    /// <summary>Letter P.</summary>
    P,

    /// <summary>Letter Q.</summary>
    Q,

    /// <summary>Letter R.</summary>
    R,

    /// <summary>Letter S.</summary>
    S,

    /// <summary>Letter T.</summary>
    T,

    /// <summary>Letter U.</summary>
    U,

    /// <summary>Letter V.</summary>
    V,

    /// <summary>Letter W.</summary>
    W,

    /// <summary>Letter X.</summary>
    X,

    /// <summary>Letter Y.</summary>
    Y,

    /// <summary>Letter Z.</summary>
    Z,

    /// <summary>Function key F1.</summary>
    F1,

    /// <summary>Function key F2.</summary>
    F2,

    /// <summary>Function key F3.</summary>
    F3,

    /// <summary>Function key F4.</summary>
    F4,

    /// <summary>Function key F5.</summary>
    F5,

    /// <summary>Function key F6.</summary>
    F6,

    /// <summary>Function key F7.</summary>
    F7,

    /// <summary>Function key F8.</summary>
    F8,

    /// <summary>Function key F9.</summary>
    F9,

    /// <summary>Function key F10.</summary>
    F10,

    /// <summary>Function key F11.</summary>
    F11,

    /// <summary>Function key F12.</summary>
    F12,
}
