using EscMark.Wayland.Abstractions.Windowing;
using EscMark.Wayland.Interop;

namespace EscMark.Wayland.Connection;

/// <summary>
/// Owns the <c>wl_display</c> connection and <c>eventfd</c> wake handle, providing non-blocking dispatch and <c>poll</c>-based event waiting.
/// </summary>
internal sealed unsafe class WaylandConnection : IDisposable
{
    private nint _display;
    private int _wakeFd = -1;
    private bool _disposed;

    public WaylandConnection()
    {
        if (!WaylandBindings.TryEnsureLoaded())
        {
            throw new InvalidOperationException("libwayland-client.so.0 could not be loaded.");
        }

        _display = WaylandBindings.DisplayConnect(null);
        if (_display == 0)
        {
            throw new InvalidOperationException("Failed to connect to the Wayland display compositor.");
        }

        _wakeFd = LibcBindings.EventFd(0u, LibcBindings.EfdNonblock | LibcBindings.EfdCloexec);
    }

    public nint Display => _display;

    public void Flush()
    {
        if (!_disposed && _display != 0)
        {
            WaylandBindings.DisplayFlush(_display);
        }
    }

    public void DispatchPending()
    {
        if (!_disposed && _display != 0)
        {
            WaylandBindings.DisplayDispatchPending(_display);
        }
    }

    public int Roundtrip()
        => !_disposed && _display != 0 ? WaylandBindings.DisplayRoundtrip(_display) : -1;

    public int Dispatch()
        => !_disposed && _display != 0 ? WaylandBindings.DisplayDispatch(_display) : -1;

    public void Wake()
    {
        int fd = Volatile.Read(ref _wakeFd);
        if (fd < 0)
        {
            return;
        }

        ulong increment = 1;
        _ = LibcBindings.Write(fd, &increment, (nuint)sizeof(ulong));
    }

    public void PollDisplayOnce(int timeoutMs)
    {
        if (_disposed || _display == 0)
        {
            return;
        }

        if (WaylandBindings.DisplayPrepareRead(_display) == 0)
        {
            WaylandBindings.DisplayFlush(_display);
            LibcBindings.PollFd pfd = new()
            {
                Fd = WaylandBindings.DisplayGetFd(_display),
                Events = LibcBindings.PollIn,
            };
            if (LibcBindings.Poll(&pfd, 1, timeoutMs) > 0 && (pfd.Revents & LibcBindings.PollIn) != 0)
            {
                if (WaylandBindings.DisplayReadEvents(_display) == 0)
                {
                    WaylandBindings.DisplayDispatchPending(_display);
                }
            }
            else
            {
                WaylandBindings.DisplayCancelRead(_display);
            }
        }
        else
        {
            WaylandBindings.DisplayDispatchPending(_display);
        }
    }

    public bool WaitEvent(
        int timeoutMs,
        WaylandEventQueue queue,
        Func<int> getRepeatWaitMs,
        Action flushRepeats,
        out WindowEvent? windowEvent)
    {
        if (_disposed || _display == 0)
        {
            windowEvent = null;
            return false;
        }

        long startMs = Environment.TickCount64;
        int remainingMs = Math.Max(0, timeoutMs);
        LibcBindings.PollFd* fds = stackalloc LibcBindings.PollFd[2];

        while (!_disposed)
        {
            int repeatWait = getRepeatWaitMs();
            int pollTimeout = remainingMs;
            if (repeatWait >= 0 && (pollTimeout < 0 || repeatWait < pollTimeout))
            {
                pollTimeout = repeatWait;
            }

            while (WaylandBindings.DisplayPrepareRead(_display) != 0)
            {
                WaylandBindings.DisplayDispatchPending(_display);
                flushRepeats();
                if (queue.TryDequeue(out windowEvent))
                {
                    return true;
                }
            }

            WaylandBindings.DisplayFlush(_display);

            fds[0].Fd = WaylandBindings.DisplayGetFd(_display);
            fds[0].Events = LibcBindings.PollIn;
            fds[0].Revents = 0;

            nuint nfds = 1;
            if (_wakeFd >= 0)
            {
                fds[1].Fd = _wakeFd;
                fds[1].Events = LibcBindings.PollIn;
                fds[1].Revents = 0;
                nfds = 2;
            }

            int pollResult = LibcBindings.Poll(fds, nfds, pollTimeout);
            if (pollResult > 0 && (fds[0].Revents & LibcBindings.PollIn) != 0)
            {
                if (WaylandBindings.DisplayReadEvents(_display) == 0)
                {
                    WaylandBindings.DisplayDispatchPending(_display);
                }
            }
            else
            {
                WaylandBindings.DisplayCancelRead(_display);
                if (pollResult > 0 && (fds[0].Revents & (LibcBindings.PollErr | LibcBindings.PollHup)) != 0)
                {
                    queue.Enqueue(new WindowEvent.CloseRequested());
                }
            }

            if (nfds == 2 && pollResult > 0 && (fds[1].Revents & LibcBindings.PollIn) != 0)
            {
                DrainWakeFd();
                queue.Enqueue(new WindowEvent.Wakeup());
            }

            flushRepeats();
            if (queue.TryDequeue(out windowEvent))
            {
                return true;
            }

            long elapsed = Environment.TickCount64 - startMs;
            if (timeoutMs >= 0 && elapsed >= timeoutMs)
            {
                windowEvent = null;
                return false;
            }

            if (timeoutMs >= 0)
            {
                remainingMs = (int)Math.Max(0, timeoutMs - elapsed);
            }
        }

        windowEvent = null;
        return false;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_display != 0)
        {
            WaylandBindings.DisplayDisconnect(_display);
            _display = 0;
        }

        int wakeFd = Interlocked.Exchange(ref _wakeFd, -1);
        if (wakeFd >= 0)
        {
            _ = LibcBindings.Close(wakeFd);
        }
    }

    private void DrainWakeFd()
    {
        int fd = Volatile.Read(ref _wakeFd);
        if (fd < 0)
        {
            return;
        }

        ulong value;
        while (LibcBindings.Read(fd, &value, (nuint)sizeof(ulong)) > 0)
        {
        }
    }
}
