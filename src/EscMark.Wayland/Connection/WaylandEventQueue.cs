using EscMark.Wayland.Abstractions.Windowing;

namespace EscMark.Wayland.Connection;

/// <summary>
/// Thread-safe FIFO queue of <see cref="WindowEvent"/> instances produced by Wayland protocol dispatchers and wakeup signals.
/// </summary>
internal sealed class WaylandEventQueue
{
    private readonly Queue<WindowEvent> _events = new();
    private readonly Lock _lock = new();

    public void Enqueue(WindowEvent windowEvent)
    {
        lock (_lock)
        {
            _events.Enqueue(windowEvent);
        }
    }

    public bool TryDequeue(out WindowEvent? windowEvent)
    {
        lock (_lock)
        {
            if (_events.Count > 0)
            {
                windowEvent = _events.Dequeue();
                return true;
            }
        }

        windowEvent = null;
        return false;
    }
}
