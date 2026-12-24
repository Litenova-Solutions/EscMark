namespace EscMark.Workbench.Abstractions.Views.Dialogs;

/// <summary>
/// Read-only view of the active modal dialog overlay, help scroll position, and dialog button layouts.
/// </summary>
public interface IDialogView
{
    /// <summary>Currently active modal overlay.</summary>
    ActiveOverlay Overlay { get; }

    /// <summary>Zero-based scroll line offset inside the Help keybindings dialog.</summary>
    int HelpScrollLine { get; }

    /// <summary>Computes physical-pixel geometry for the About EscMark modal dialog.</summary>
    AboutDialogLayout ComputeAboutLayout();

    /// <summary>Computes physical-pixel geometry for the unsaved-changes confirmation dialog.</summary>
    UnsavedDialogLayout ComputeUnsavedLayout();

    /// <summary>Computes physical-pixel geometry for the interactive preview Image Viewer modal.</summary>
    /// <param name="viewer">Active image viewer overlay state.</param>
    ImageViewerLayout ComputeImageViewerLayout(ActiveOverlay.ImageViewer viewer);
}
