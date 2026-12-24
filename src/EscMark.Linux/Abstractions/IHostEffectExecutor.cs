using EscMark.Workbench.Abstractions.Input;

namespace EscMark.Linux.Abstractions;

/// <summary>
/// Executes drained <see cref="HostEffect"/> commands against an <see cref="IWindowHost"/>.
/// </summary>
internal interface IHostEffectExecutor
{
    /// <summary>Applies all supplied host effects and returns whether the host should keep running.</summary>
    /// <param name="effects">Host effects drained from the workbench session.</param>
    /// <param name="host">Target desktop window host operations.</param>
    bool Execute(IReadOnlyList<HostEffect> effects, IWindowHost host);
}
