namespace EscMark.Workbench.Abstractions.Commands;

/// <summary>
/// Closed union of commands opening informational modal dialogs.
/// </summary>
public abstract class DialogCommand : WorkbenchCommand
{
    /// <summary>Initializes a dialog command.</summary>
    protected DialogCommand()
    {
    }

    /// <summary>Open the keyboard shortcut reference overlay.</summary>
    public sealed class ShowHelp : DialogCommand;

    /// <summary>Open the About EscMark modal dialog.</summary>
    public sealed class ShowAbout : DialogCommand;

    /// <summary>Open the preview Image Viewer modal for the first local image in the active document.</summary>
    public sealed class ShowImageViewer : DialogCommand;
}
