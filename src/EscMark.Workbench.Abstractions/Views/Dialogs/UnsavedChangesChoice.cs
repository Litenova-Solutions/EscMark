namespace EscMark.Workbench.Abstractions.Views.Dialogs;

/// <summary>
/// Selectable actions in the unsaved changes confirmation dialog.
/// </summary>
public enum UnsavedChangesChoice : byte
{
    /// <summary>Save edits to disk and complete the pending action.</summary>
    Save = 0,

    /// <summary>Discard unsaved edits and complete the pending action.</summary>
    DontSave = 1,

    /// <summary>Dismiss the dialog and remain in the current document.</summary>
    Cancel = 2,
}
