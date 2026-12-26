namespace EscMark.Workbench.Navigation;

/// <summary>
/// Bounded Back/Forward navigation stack preserving document paths, scroll positions, and editor caret locations.
/// </summary>
internal sealed class NavigationHistory
{
    private const int MaxEntries = 64;

    private readonly List<NavigationLocation> _back = [];
    private readonly List<NavigationLocation> _forward = [];

    /// <summary>Whether at least one previous location is available on the back stack.</summary>
    public bool CanGoBack => _back.Count > 0;

    /// <summary>Whether at least one next location is available on the forward stack.</summary>
    public bool CanGoForward => _forward.Count > 0;

    /// <summary>Peeks the next location that <see cref="TryStepBack"/> or <see cref="TryStepForward"/> will jump to.</summary>
    public NavigationLocation? Peek(bool forward)
    {
        List<NavigationLocation> stack = forward ? _forward : _back;
        return stack.Count > 0 ? stack[^1] : null;
    }

    /// <summary>Records <paramref name="location"/> before navigating away and clears the forward stack.</summary>
    public void Record(NavigationLocation location)
    {
        if (_back.Count > 0 && _back[^1].IsSamePositionAs(location))
        {
            _forward.Clear();
            return;
        }

        PushBounded(_back, location);
        _forward.Clear();
    }

    /// <summary>Pops the most recent back location while pushing <paramref name="current"/> onto the forward stack.</summary>
    public bool TryStepBack(NavigationLocation current, out NavigationLocation target)
    {
        if (_back.Count == 0)
        {
            target = default;
            return false;
        }

        target = _back[^1];
        _back.RemoveAt(_back.Count - 1);
        PushBounded(_forward, current);
        return true;
    }

    /// <summary>Pops the most recent forward location while pushing <paramref name="current"/> onto the back stack.</summary>
    public bool TryStepForward(NavigationLocation current, out NavigationLocation target)
    {
        if (_forward.Count == 0)
        {
            target = default;
            return false;
        }

        target = _forward[^1];
        _forward.RemoveAt(_forward.Count - 1);
        PushBounded(_back, current);
        return true;
    }

    private static void PushBounded(List<NavigationLocation> stack, NavigationLocation location)
    {
        if (stack.Count >= MaxEntries)
        {
            stack.RemoveAt(0);
        }

        stack.Add(location);
    }
}
