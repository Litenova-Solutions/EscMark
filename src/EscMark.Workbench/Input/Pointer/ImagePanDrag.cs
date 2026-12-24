using EscMark.Workbench.Abstractions.Input;

namespace EscMark.Workbench.Input.Pointer;

/// <summary>
/// Active pointer drag strategy for panning the image inside <see cref="Abstractions.Views.Dialogs.ActiveOverlay.ImageViewer"/>.
/// </summary>
internal sealed class ImagePanDrag : IActiveDrag
{
    private readonly Workbench _workbench;
    private int _lastX;
    private int _lastY;

    /// <summary>Starts a new pan drag anchored at (<paramref name="startX"/>, <paramref name="startY"/>).</summary>
    public ImagePanDrag(Workbench workbench, int startX, int startY)
    {
        ArgumentNullException.ThrowIfNull(workbench);
        _workbench = workbench;
        _lastX = startX;
        _lastY = startY;
    }

    /// <inheritdoc />
    public void OnMove(int x, int y)
    {
        int dx = x - _lastX;
        int dy = y - _lastY;
        _lastX = x;
        _lastY = y;

        if (dx == 0 && dy == 0)
        {
            return;
        }

        _workbench.PanImageViewer(dx, dy);
    }

    /// <inheritdoc />
    public void OnUp(int x, int y)
    {
        _workbench.Chrome.SetCursorShape(PointerCursor.Move);
        _workbench.IsRepaintRequired = true;
    }
}
