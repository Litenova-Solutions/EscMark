using EscMark.Workbench.Abstractions.Commands;

namespace EscMark.Workbench.Commands;

/// <summary>
/// Handles one domain category of <see cref="WorkbenchCommand"/>.
/// </summary>
internal interface ICommandHandler
{
    /// <summary>Base command union type handled by this handler.</summary>
    Type CommandCategory { get; }

    /// <summary>Executes a command belonging to <see cref="CommandCategory"/>.</summary>
    void Handle(WorkbenchCommand command);
}
