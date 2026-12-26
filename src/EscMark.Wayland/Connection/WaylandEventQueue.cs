using EscMark.Wayland.Abstractions.Windowing;

namespace EscMark.Wayland.Connection;

/// <summary>
/// Thread-safe FIFO queue of <see cref="WindowEvent"/> instances that coalesces consecutive pointer motion events with matching button state.
/// </summary>
internal sealed class WaylandEventQueue
{
    private readonly Lock _lock = new();
    private WindowEvent?[] _items = new WindowEvent?[32];
    private int _head;
    private int _count;

    public void Enqueue(WindowEvent windowEvent)
    {
        lock (_lock)
        {
            int mask = _items.Length - 1;
            if (_count > 0 && windowEvent is WindowEvent.PointerMove nextMove)
            {
                int tail = (_head + _count - 1) & mask;
                if (_items[tail] is WindowEvent.PointerMove prevMove
                    && prevMove.PrimaryButtonHeld == nextMove.PrimaryButtonHeld)
                {
                    _items[tail] = nextMove;
                    return;
                }
            }

            if (_count == _items.Length)
            {
                Grow();
                mask = _items.Length - 1;
            }

            _items[(_head + _count) & mask] = windowEvent;
            _count++;
        }
    }

    public bool TryDequeue(out WindowEvent? windowEvent)
    {
        lock (_lock)
        {
            if (_count > 0)
            {
                windowEvent = _items[_head];
                _items[_head] = null;
                _head = (_head + 1) & (_items.Length - 1);
                _count--;
                return true;
            }
        }

        windowEvent = null;
        return false;
    }

    private void Grow()
    {
        int oldLen = _items.Length;
        WindowEvent?[] next = new WindowEvent?[oldLen * 2];
        int firstLen = oldLen - _head;
        Array.Copy(_items, _head, next, 0, firstLen);
        if (_head > 0)
        {
            Array.Copy(_items, 0, next, firstLen, _head);
        }

        _items = next;
        _head = 0;
    }
}
