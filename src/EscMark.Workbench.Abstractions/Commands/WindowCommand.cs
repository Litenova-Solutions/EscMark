namespace EscMark.Workbench.Abstractions.Commands;

/// <summary>
/// Closed union of commands controlling the host window frame and application lifecycle.
/// </summary>
public abstract class WindowCommand : WorkbenchCommand
{
    /// <summary>Initializes a window command.</summary>
    protected WindowCommand()
    {
    }

    /// <summary>Toggle between integrated custom titlebar and native OS window frame.</summary>
    public sealed class ToggleNativeFrame : WindowCommand;

    /// <summary>Minimize the application window.</summary>
    public sealed class Minimize : WindowCommand;

    /// <summary>Toggle maximized or restored window state.</summary>
    public sealed class ToggleMaximize : WindowCommand;

    /// <summary>Close the application window.</summary>
    public sealed class Close : WindowCommand;

    /// <summary>Quit the application.</summary>
    public sealed class Quit : WindowCommand;
}
