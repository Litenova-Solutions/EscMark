using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Settings;

namespace EscMark.Workbench.Abstractions.Views.Dialogs;

/// <summary>
/// Shared physical-pixel geometry for the 3-button unsaved changes confirmation dialog.
/// </summary>
public sealed class UnsavedDialogLayout
{
    /// <summary>Outer modal bounding rectangle.</summary>
    public required PaneRect BoxRect { get; init; }

    /// <summary>Bounding rectangle of the left-aligned Don't Save button.</summary>
    public required PaneRect DontSaveButton { get; init; }

    /// <summary>Bounding rectangle of the Cancel button.</summary>
    public required PaneRect CancelButton { get; init; }

    /// <summary>Bounding rectangle of the right-aligned primary Save button.</summary>
    public required PaneRect SaveButton { get; init; }

    /// <summary>Returns the choice button under (<paramref name="x"/>, <paramref name="y"/>), or <see langword="null"/>.</summary>
    /// <param name="x">Pointer X coordinate in physical pixels.</param>
    /// <param name="y">Pointer Y coordinate in physical pixels.</param>
    public UnsavedChangesChoice? HitTestButton(int x, int y)
    {
        if (SaveButton.Contains(x, y))
        {
            return UnsavedChangesChoice.Save;
        }

        if (CancelButton.Contains(x, y))
        {
            return UnsavedChangesChoice.Cancel;
        }

        if (DontSaveButton.Contains(x, y))
        {
            return UnsavedChangesChoice.DontSave;
        }

        return null;
    }
}
