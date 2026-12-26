using EscMark.Workbench.Abstractions.Commands;

namespace EscMark.Workbench.Commands;

/// <summary>Handles in-document navigation commands such as link picker and heading jumps.</summary>
internal sealed class NavigationCommandHandler : ICommandHandler
{
    private readonly Workbench _workbench;

    public NavigationCommandHandler(Workbench workbench)
    {
        ArgumentNullException.ThrowIfNull(workbench);
        _workbench = workbench;
    }

    public Type CommandCategory => typeof(NavigationCommand);

    public void Handle(WorkbenchCommand command)
    {
        switch (command)
        {
            case NavigationCommand.OpenLinks:
                _workbench.OpenLinkPicker();
                break;

            case NavigationCommand.PrevHeading:
                _workbench.JumpHeading(forward: false);
                break;

            case NavigationCommand.NextHeading:
                _workbench.JumpHeading(forward: true);
                break;

            case NavigationCommand.GoBack:
                _workbench.NavigateHistory(forward: false);
                break;

            case NavigationCommand.GoForward:
                _workbench.NavigateHistory(forward: true);
                break;
        }
    }
}
