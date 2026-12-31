using System.Text;
using EscMark.Wayland.Abstractions.Windowing;
using EscMark.Wayland.Interop;

namespace EscMark.Wayland.Input;

/// <summary>
/// Owns the <c>libxkbcommon</c> context, keymap, and modifier state, translating Linux evdev keycodes into logical keys and UTF-8 text.
/// </summary>
internal sealed unsafe class XkbKeyboardState : IDisposable
{
    private const int MapPrivate = 0x02;

    private readonly XkbKeysymMap _keysymMap = new();
    private nint _context;
    private nint _keymap;
    private nint _state;
    private nint _composeTable;
    private nint _composeState;
    private bool _disposed;

    public XkbKeyboardState()
    {
        if (XkbBindings.TryEnsureLoaded())
        {
            _context = XkbBindings.ContextNew(XkbBindings.ContextNoFlags);
            if (_context != 0)
            {
                InitializeCompose();
            }
        }
    }

    public WindowKeyModifiers CurrentModifiers { get; private set; }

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
                }

                if (_keymap != 0)
                {
                    XkbBindings.KeymapUnref(_keymap);
                }

                _keymap = newKeymap;
                _state = newState;
                if (_composeState != 0)
                {
                    XkbBindings.ComposeStateReset(_composeState);
                }

                CurrentModifiers = WindowKeyModifiers.None;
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

    public void TranslateKey(
        uint evdevKeycode,
        out WindowKey key,
        out WindowKeyModifiers modifiers,
        out string? utf8Text,
        out bool isModifier)
    {
        uint xkbKeycode = evdevKeycode + 8u;
        uint keysym = _state != 0 ? XkbBindings.StateKeyGetOneSym(_state, xkbKeycode) : 0u;
        isModifier = _keysymMap.IsModifierKeysym(keysym);
        key = _keysymMap.Map(keysym);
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

        if (!isModifier && _composeState != 0)
        {
            XkbBindings.ComposeStateFeed(_composeState, keysym);
            int status = XkbBindings.ComposeStateGetStatus(_composeState);
            if (status == XkbBindings.ComposeComposing)
            {
                return;
            }

            if (status == XkbBindings.ComposeCancelled)
            {
                XkbBindings.ComposeStateReset(_composeState);
                return;
            }

            if (status == XkbBindings.ComposeComposed)
            {
                Span<byte> composeBuffer = stackalloc byte[64];
                fixed (byte* composePtr = composeBuffer)
                {
                    int written = XkbBindings.ComposeStateGetUtf8(_composeState, composePtr, (nuint)composeBuffer.Length);
                    XkbBindings.ComposeStateReset(_composeState);
                    if (written <= 0)
                    {
                        return;
                    }

                    int count = Math.Min(written, composeBuffer.Length);
                    string text = Encoding.UTF8.GetString(composeBuffer.Slice(0, count));
                    if (IsPrintableText(text))
                    {
                        utf8Text = text;
                    }
                }

                return;
            }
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
            if (IsPrintableText(text))
            {
                utf8Text = text;
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        CurrentModifiers = WindowKeyModifiers.None;

        if (_composeState != 0)
        {
            XkbBindings.ComposeStateUnref(_composeState);
            _composeState = 0;
        }

        if (_composeTable != 0)
        {
            XkbBindings.ComposeTableUnref(_composeTable);
            _composeTable = 0;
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

        if (_context != 0)
        {
            XkbBindings.ContextUnref(_context);
            _context = 0;
        }
    }

    private void InitializeCompose()
    {
        if (!XkbBindings.ComposeAvailable)
        {
            return;
        }

        string locale = Environment.GetEnvironmentVariable("LC_ALL")
            ?? Environment.GetEnvironmentVariable("LC_CTYPE")
            ?? Environment.GetEnvironmentVariable("LANG")
            ?? "C";
        if (string.IsNullOrWhiteSpace(locale))
        {
            locale = "C";
        }

        _composeTable = TryCreateComposeTable(locale);
        if (_composeTable == 0 && !string.Equals(locale, "C", StringComparison.Ordinal))
        {
            _composeTable = TryCreateComposeTable("C");
        }

        if (_composeTable != 0)
        {
            _composeState = XkbBindings.ComposeStateNew(_composeTable, XkbBindings.ComposeStateNoFlags);
        }
    }

    private nint TryCreateComposeTable(string locale)
    {
        byte* localePtr = Utf8Marshaler.AllocNullTerminated(locale);
        try
        {
            return XkbBindings.ComposeTableNewFromLocale(_context, localePtr, XkbBindings.ComposeCompileNoFlags);
        }
        finally
        {
            Utf8Marshaler.Free(localePtr);
        }
    }

    private static bool IsPrintableText(string text)
    {
        if (text.Length == 0)
        {
            return false;
        }

        foreach (char character in text)
        {
            if (character < 0x20 || character == 0x7F)
            {
                return false;
            }
        }

        return true;
    }
}
