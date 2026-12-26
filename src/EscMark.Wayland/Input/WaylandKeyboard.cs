using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using EscMark.Wayland.Abstractions.Windowing;
using EscMark.Wayland.Connection;
using EscMark.Wayland.Interop;

namespace EscMark.Wayland.Input;

/// <summary>
/// Owns the <c>wl_keyboard</c> proxy, dispatches key and modifier events through <see cref="XkbKeyboardState"/>, and manages compositor key repeat.
/// </summary>
internal sealed unsafe class WaylandKeyboard : IDisposable
{
    private readonly WaylandEventQueue _events;
    private readonly XkbKeyboardState _xkb = new();
    private readonly uint _seatVersion;
    private GCHandle _selfHandle;
    private nint _keyboardProxy;

    private int _repeatRate;
    private int _repeatDelayMs;
    private uint _repeatKeycode;
    private bool _hasRepeatKey;
    private long _nextRepeatMs;
    private bool _disposed;

    public WaylandKeyboard(nint seat, uint seatVersion, WaylandEventQueue events)
    {
        ArgumentNullException.ThrowIfNull(events);
        _events = events;
        _seatVersion = seatVersion;
        _selfHandle = GCHandle.Alloc(this);

        Span<WaylandBindings.WlArgument> args = stackalloc WaylandBindings.WlArgument[1];
        args[0].O = 0;
        _keyboardProxy = WaylandBindings.MarshalArgs(seat, 1u, WaylandProtocolTables.Instance.WlKeyboard, seatVersion, 0u, args);
        if (_keyboardProxy != 0)
        {
            _ = WaylandBindings.ProxyAddDispatcher(
                _keyboardProxy,
                &KeyboardDispatcher,
                null,
                (void*)GCHandle.ToIntPtr(_selfHandle));
        }
    }

    public WindowKeyModifiers CurrentModifiers => _xkb.CurrentModifiers;

    public uint LastInputSerial { get; private set; }

    public int GetRepeatWaitMs(long nowMs)
    {
        if (!_hasRepeatKey || _repeatRate <= 0)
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

    public void FlushRepeats()
    {
        if (_disposed || !_hasRepeatKey || _repeatRate <= 0)
        {
            return;
        }

        long nowMs = Environment.TickCount64;
        long intervalMs = Math.Max(1, 1000 / _repeatRate);
        while (_hasRepeatKey && nowMs >= _nextRepeatMs)
        {
            _nextRepeatMs += intervalMs;
            _xkb.TranslateKey(_repeatKeycode, out WindowKey key, out WindowKeyModifiers mods, out string? utf8Text, out _);
            if (key != WindowKey.Unknown)
            {
                _events.Enqueue(new WindowEvent.KeyDown { Key = key, Modifiers = mods, IsRepeat = true });
            }

            if (!string.IsNullOrEmpty(utf8Text))
            {
                _events.Enqueue(new WindowEvent.TextInput { Text = utf8Text });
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
        ClearRepeat();
        _xkb.Dispose();
        Utf8Marshaler.DestroyProxy(ref _keyboardProxy, releaseOpcode: 0u, hasDestructor: _seatVersion >= 3u);
        if (_selfHandle.IsAllocated)
        {
            _selfHandle.Free();
        }
    }

    private void ClearRepeat()
    {
        _repeatKeycode = 0;
        _hasRepeatKey = false;
        _nextRepeatMs = 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int KeyboardDispatcher(
        void* implementation,
        void* target,
        uint opcode,
        WaylandBindings.WlMessage* message,
        WaylandBindings.WlArgument* args)
    {
        if (target == null || args == null)
        {
            return 0;
        }

        nint userData = WaylandBindings.ProxyGetUserData((nint)target);
        if (userData == 0)
        {
            return 0;
        }

        GCHandle handle = GCHandle.FromIntPtr(userData);
        if (!handle.IsAllocated || handle.Target is not WaylandKeyboard self || self._disposed)
        {
            return 0;
        }

        self.HandleEvent(opcode, args);
        return 0;
    }

    private void HandleEvent(uint opcode, WaylandBindings.WlArgument* args)
    {
        switch (opcode)
        {
            case 0u: // keymap(format, fd, size)
                _xkb.LoadKeymap(args[0].U, args[1].H, args[2].U);
                ClearRepeat();
                break;

            case 1u: // enter
                LastInputSerial = args[0].U;
                break;

            case 2u: // leave
                ClearRepeat();
                break;

            case 3u: // key(serial, time, key, state)
                LastInputSerial = args[0].U;
                uint scancode = args[2].U;
                if (args[3].U == WaylandProtocolTables.KeyStatePressed)
                {
                    _xkb.TranslateKey(scancode, out WindowKey key, out WindowKeyModifiers mods, out string? utf8Text, out bool isModifier);
                    if (_repeatRate > 0 && !isModifier)
                    {
                        _repeatKeycode = scancode;
                        _hasRepeatKey = true;
                        _nextRepeatMs = Environment.TickCount64 + _repeatDelayMs;
                    }

                    if (key != WindowKey.Unknown)
                    {
                        _events.Enqueue(new WindowEvent.KeyDown { Key = key, Modifiers = mods, IsRepeat = false });
                    }

                    if (!string.IsNullOrEmpty(utf8Text))
                    {
                        _events.Enqueue(new WindowEvent.TextInput { Text = utf8Text });
                    }
                }
                else if (_hasRepeatKey && scancode == _repeatKeycode)
                {
                    ClearRepeat();
                }

                break;

            case 4u: // modifiers(serial, depressed, latched, locked, group)
                _xkb.UpdateModifiers(args[1].U, args[2].U, args[3].U, args[4].U);
                break;

            case 5u: // repeat_info(rate, delay)
                _repeatRate = Math.Max(0, args[0].I);
                _repeatDelayMs = Math.Max(0, args[1].I);
                if (_repeatRate == 0)
                {
                    ClearRepeat();
                }

                break;
        }
    }
}
