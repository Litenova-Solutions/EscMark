namespace EscMark.Workbench.Abstractions.Views.Dialogs;

/// <summary>
/// Interactive buttons in the About EscMark modal dialog.
/// </summary>
public enum AboutDialogButton : byte
{
    /// <summary>Copy diagnostic version information to the clipboard.</summary>
    CopyInfo,

    /// <summary>Close the About dialog.</summary>
    Close,
}
