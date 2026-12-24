namespace EscMark.Workbench.Abstractions.Commands;

/// <summary>
/// Base type for domain-scoped closed command unions dispatched by the workbench chrome and input handlers.
/// </summary>
public abstract class WorkbenchCommand
{
    /// <summary>Initializes a workbench command.</summary>
    protected WorkbenchCommand()
    {
    }

    /// <summary>No operation (used for separators and submenu parent rows).</summary>
    public sealed class None : WorkbenchCommand;

    /// <summary>Shared no-op command instance.</summary>
    public static WorkbenchCommand NoOp { get; } = new None();
}
