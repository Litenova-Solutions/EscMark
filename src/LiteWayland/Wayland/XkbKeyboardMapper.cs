using System.Text;
using LiteWayland.Abstractions.Windowing;
using LiteWayland.Interop;

namespace LiteWayland.Wayland;

/// <summary>
/// Translates Wayland evdev keycodes to <see cref="WindowKey"/> values and
/// UTF-8 text through an xkbcommon keymap, and tracks compositor key repeat.
/// </summary>
internal sealed unsafe class XkbKeyboardMapper : IDisposable
{
    private const int MapPrivate = 0x02;

    private nint _context;
    private nint _keymap;
    private nint _state;

    private int _repeatRate;
    private int _repeatDelayMs;
    private uint _repeatKeycode;
    private bool _hasRepeatKey;
    private long _nextRepeatMs;
    private bool _disposed;

    /// <summary>Creates a mapper and an xkbcommon context when the library is available.</summary>
    public XkbKeyboardMapper()
    {
        if (XkbBindings.TryEnsureLoaded())
        {
            _context = XkbBindings.ContextNew(XkbBindings.ContextNoFlags);
        }
    }

    /// <summary>Modifiers active in the current xkbcommon state.</summary>
    public WindowKeyModifiers CurrentModifiers { get; private set; }

    /// <summary>
    /// Loads an xkbcommon keymap received from the compositor. The supplied
    /// file descriptor is always closed before this method returns.
    /// </summary>
    /// <param name="format">Keymap format sent by the compositor.</param>
    /// <param name="fd">Keymap file descriptor. Ownership passes to this method.</param>
    /// <param name="size">Keymap size in bytes.</param>
    public void LoadKeymap(uint format, int fd, uint size)
    {
        try
        {
            if (_disposed || format != WaylandProtocolTables.KeyboardKeymapFormatXkbV1 || _context == 0 || size == 0)
            {
                return;
            }

            nint mapping = LibcBindings.Mmap(0, size, LibcBindings.ProtRead, MapPrivate, fd, 0);
            if (mapping == 0 || mapping == LibcBindings.MapFailed)
            {
                return;
            }

            try
            {
                nint newKeymap = XkbBindings.KeymapNewFromString(
                    _context,
                    (byte*)mapping,
                    XkbBindings.KeymapFormatTextV1,
                    XkbBindings.KeymapCompileNoFlags);
                if (newKeymap == 0)
                {
                    return;
                }

                nint newState = XkbBindings.StateNew(newKeymap);
                if (newState == 0)
                {
                    XkbBindings.KeymapUnref(newKeymap);
                    return;
                }

                if (_state != 0)
                {
                    XkbBindings.StateUnref(_state);
                    _state = 0;
                }

                if (_keymap != 0)
                {
                    XkbBindings.KeymapUnref(_keymap);
                    _keymap = 0;
                }

                _keymap = newKeymap;
                _state = newState;
                CurrentModifiers = WindowKeyModifiers.None;
                ClearRepeat();
            }
            finally
            {
                LibcBindings.Munmap(mapping, size);
            }
        }
        finally
        {
            LibcBindings.Close(fd);
        }
    }

    /// <summary>Applies a compositor modifier mask update and refreshes <see cref="CurrentModifiers"/>.</summary>
    /// <param name="depressed">Depressed modifier mask.</param>
    /// <param name="latched">Latched modifier mask.</param>
    /// <param name="locked">Locked modifier mask.</param>
    /// <param name="group">Active layout group.</param>
    public void UpdateModifiers(uint depressed, uint latched, uint locked, uint group)
    {
        if (_disposed || _state == 0)
        {
            return;
        }

        XkbBindings.StateUpdateMask(_state, depressed, latched, locked, 0, 0, group);

        WindowKeyModifiers modifiers = WindowKeyModifiers.None;
        if (XkbBindings.StateModNameIsActive(_state, "Shift", XkbBindings.StateModEffective) != 0)
        {
            modifiers |= WindowKeyModifiers.Shift;
        }

        if (XkbBindings.StateModNameIsActive(_state, "Control", XkbBindings.StateModEffective) != 0)
        {
            modifiers |= WindowKeyModifiers.Control;
        }

        if (XkbBindings.StateModNameIsActive(_state, "Mod1", XkbBindings.StateModEffective) != 0)
        {
            modifiers |= WindowKeyModifiers.Alt;
        }

        if (XkbBindings.StateModNameIsActive(_state, "Mod4", XkbBindings.StateModEffective) != 0)
        {
            modifiers |= WindowKeyModifiers.Super;
        }

        CurrentModifiers = modifiers;
    }

    /// <summary>Stores compositor key repeat settings. A rate of zero disables repeat.</summary>
    /// <param name="ratePerSecond">Repeat rate in keys per second.</param>
    /// <param name="delayMs">Delay before repeat starts, in milliseconds.</param>
    public void SetRepeatInfo(int ratePerSecond, int delayMs)
    {
        _repeatRate = Math.Max(0, ratePerSecond);
        _repeatDelayMs = Math.Max(0, delayMs);
        if (_repeatRate == 0)
        {
            ClearRepeat();
        }
    }

    /// <summary>
    /// Translates a key press. The evdev keycode is converted to an xkbcommon
    /// keycode by adding 8. Control characters and text produced while
    /// Control, Alt, or Super is active are suppressed in the text output.
    /// A repeating key is recorded when repeat is enabled and the keysym is
    /// not a pure modifier keysym.
    /// </summary>
    /// <param name="evdevKeycode">Linux evdev keycode from <c>wl_keyboard.key</c>.</param>
    /// <param name="key">Translated logical key.</param>
    /// <param name="modifiers">Modifiers active for this press.</param>
    /// <param name="utf8Text">Decoded text for this press, or null when no text should be emitted.</param>
    public void TranslateKeyPress(uint evdevKeycode, out WindowKey key, out WindowKeyModifiers modifiers, out string? utf8Text)
    {
        TranslateCore(evdevKeycode, out key, out modifiers, out utf8Text, out uint keysym);

        if (_repeatRate > 0 && IsModifierKeysym(keysym) == false)
        {
            _repeatKeycode = evdevKeycode;
            _hasRepeatKey = true;
            _nextRepeatMs = Environment.TickCount64 + _repeatDelayMs;
        }
    }

    /// <summary>Stops repeat when the released key is the repeating key.</summary>
    /// <param name="evdevKeycode">Linux evdev keycode that was released.</param>
    public void NotifyKeyRelease(uint evdevKeycode)
    {
        if (_hasRepeatKey && evdevKeycode == _repeatKeycode)
        {
            ClearRepeat();
        }
    }

    /// <summary>Stops any active key repeat.</summary>
    public void ClearRepeat()
    {
        _repeatKeycode = 0;
        _hasRepeatKey = false;
        _nextRepeatMs = 0;
    }

    /// <summary>Returns milliseconds until the next repeat tick, or -1 when no key is repeating.</summary>
    /// <param name="nowMs">Current monotonic time in milliseconds, from <see cref="Environment.TickCount64"/>.</param>
    /// <returns>Milliseconds to wait, zero when a repeat is due, or -1 when idle.</returns>
    public int GetRepeatWaitMs(long nowMs)
    {
        if (_hasRepeatKey == false || _repeatRate <= 0)
        {
            return -1;
        }

        long wait = _nextRepeatMs - nowMs;
        if (wait <= 0)
        {
            return 0;
        }

        return wait > int.MaxValue ? int.MaxValue : (int)wait;
    }

    /// <summary>
    /// Produces the next repeat event when one is due and advances the
    /// schedule by the configured repeat interval.
    /// </summary>
    /// <param name="nowMs">Current monotonic time in milliseconds, from <see cref="Environment.TickCount64"/>.</param>
    /// <param name="key">Translated logical key for the repeating key.</param>
    /// <param name="modifiers">Modifiers active at poll time.</param>
    /// <param name="utf8Text">Decoded text for the repeating key, or null when no text should be emitted.</param>
    /// <returns>True when a repeat event is due.</returns>
    public bool TryPollRepeat(long nowMs, out WindowKey key, out WindowKeyModifiers modifiers, out string? utf8Text)
    {
        key = WindowKey.Unknown;
        modifiers = CurrentModifiers;
        utf8Text = null;

        if (_disposed || _hasRepeatKey == false || _repeatRate <= 0 || nowMs < _nextRepeatMs)
        {
            return false;
        }

        uint repeatKeycode = _repeatKeycode;
        long intervalMs = Math.Max(1, 1000 / _repeatRate);
        _nextRepeatMs += intervalMs;

        TranslateCore(repeatKeycode, out key, out modifiers, out utf8Text, out _);
        return true;
    }

    /// <summary>Releases the xkbcommon state, keymap, and context.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        GC.SuppressFinalize(this);
        ClearRepeat();
        CurrentModifiers = WindowKeyModifiers.None;

        if (_state != 0)
        {
            XkbBindings.StateUnref(_state);
            _state = 0;
        }

        if (_keymap != 0)
        {
            XkbBindings.KeymapUnref(_keymap);
            _keymap = 0;
        }

        if (_context != 0)
        {
            XkbBindings.ContextUnref(_context);
            _context = 0;
        }
    }

    /// <summary>Translates a keycode without changing repeat state.</summary>
    /// <param name="evdevKeycode">Linux evdev keycode.</param>
    /// <param name="key">Translated logical key.</param>
    /// <param name="modifiers">Modifiers active for this key.</param>
    /// <param name="utf8Text">Decoded text, or null when no text should be emitted.</param>
    /// <param name="keysym">Raw xkbcommon keysym for this key.</param>
    private void TranslateCore(
        uint evdevKeycode,
        out WindowKey key,
        out WindowKeyModifiers modifiers,
        out string? utf8Text,
        out uint keysym)
    {
        uint xkbKeycode = evdevKeycode + 8u;
        keysym = 0;
        if (_state != 0)
        {
            keysym = XkbBindings.StateKeyGetOneSym(_state, xkbKeycode);
        }

        key = MapKeysym(keysym);
        modifiers = CurrentModifiers;
        utf8Text = null;

        if (_state == 0 || keysym == 0)
        {
            return;
        }

        if ((modifiers & (WindowKeyModifiers.Control | WindowKeyModifiers.Alt | WindowKeyModifiers.Super)) != 0)
        {
            return;
        }

        Span<byte> buffer = stackalloc byte[64];
        fixed (byte* bufferPtr = buffer)
        {
            int written = XkbBindings.StateKeyGetUtf8(_state, xkbKeycode, bufferPtr, (nuint)buffer.Length);
            if (written <= 0)
            {
                return;
            }

            int count = Math.Min(written, buffer.Length);
            string text = Encoding.UTF8.GetString(buffer.Slice(0, count));
            if (text.Length == 0)
            {
                return;
            }

            foreach (char character in text)
            {
                if (character < 0x20 || character == 0x7F)
                {
                    return;
                }
            }

            utf8Text = text;
        }
    }

    /// <summary>Maps an xkbcommon keysym to a logical key.</summary>
    /// <param name="keysym">Raw xkbcommon keysym.</param>
    /// <returns>The logical key, or <see cref="WindowKey.Unknown"/> when unmapped.</returns>
    private static WindowKey MapKeysym(uint keysym)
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

    /// <summary>Reports whether a keysym is a pure modifier keysym in the range 0xFFE1 to 0xFFEE.</summary>
    /// <param name="keysym">Raw xkbcommon keysym.</param>
    /// <returns>True for modifier keysyms excluded from repeat.</returns>
    private static bool IsModifierKeysym(uint keysym)
        => keysym >= 0xFFE1u && keysym <= 0xFFEEu;
}
