namespace EscMark.Workbench.Input.Pointer;

/// <summary>
/// Strategy contract for an active pointer drag gesture (pane divider resize, scrollbar drag, or text selection).
/// </summary>
internal interface IActiveDrag
{
    /// <summary>Updates the active drag gesture from pointer movement.</summary>
    void OnMove(int x, int y);

    /// <summary>Completes the active drag gesture when the primary button is released.</summary>
    void OnUp(int x, int y);
}
