namespace EscMark.Workbench.Abstractions.Commands;

/// <summary>
/// Closed union of commands navigating within the active document.
/// </summary>
public abstract class NavigationCommand : WorkbenchCommand
{
    /// <summary>Initializes a navigation command.</summary>
    protected NavigationCommand()
    {
    }

    /// <summary>Open the document link picker modal.</summary>
    public sealed class OpenLinks : NavigationCommand;

    /// <summary>Jump to the previous heading.</summary>
    public sealed class PrevHeading : NavigationCommand;

    /// <summary>Jump to the next heading.</summary>
    public sealed class NextHeading : NavigationCommand;

    /// <summary>Navigate back to the previous document or anchor location.</summary>
    public sealed class GoBack : NavigationCommand;

    /// <summary>Navigate forward to the next document or anchor location in history.</summary>
    public sealed class GoForward : NavigationCommand;
}
