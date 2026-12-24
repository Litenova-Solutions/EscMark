using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Input;

namespace EscMark.Workbench.Commands;

/// <summary>Handles host window frame and application lifecycle commands.</summary>
internal sealed class WindowCommandHandler : ICommandHandler
{
    private readonly Workbench _workbench;

    public WindowCommandHandler(Workbench workbench)
    {
        ArgumentNullException.ThrowIfNull(workbench);
        _workbench = workbench;
    }

    public Type CommandCategory => typeof(WindowCommand);

    public void Handle(WorkbenchCommand command)
    {
        switch (command)
        {
            case WindowCommand.ToggleNativeFrame:
                bool useNative = _workbench.Appearance.ToggleNativeWindowFrame();
                _workbench.EmitEffect(new HostEffect.SetNativeWindowFrame { UseNativeFrame = useNative });
                _workbench.RewrapAndRebuildLayout();
                _workbench.EmitPersistSettings();
                break;

            case WindowCommand.Minimize:
                _workbench.EmitEffect(new HostEffect.MinimizeWindow());
                break;

            case WindowCommand.ToggleMaximize:
                _workbench.EmitEffect(new HostEffect.ToggleMaximizeWindow());
                break;

            case WindowCommand.Close:
            case WindowCommand.Quit:
                _workbench.RequestQuit(force: false);
                break;
        }
    }
}
