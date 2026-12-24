using EscMark.Workbench.Abstractions.Input;

namespace EscMark.Workbench.Input;

/// <summary>
/// Thread-local queue of pending platform side effects drained by the native host after input processing.
/// </summary>
internal sealed class HostEffectQueue
{
    private readonly List<HostEffect> _pending = [];

    /// <summary>Enqueues a platform side effect for the host to execute.</summary>
    public void Emit(HostEffect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);
        _pending.Add(effect);
    }

    /// <summary>Drains all pending host side effects emitted since the last call.</summary>
    public IReadOnlyList<HostEffect> DrainEffects()
    {
        if (_pending.Count == 0)
        {
            return [];
        }

        HostEffect[] drained = _pending.ToArray();
        _pending.Clear();
        return drained;
    }
}
