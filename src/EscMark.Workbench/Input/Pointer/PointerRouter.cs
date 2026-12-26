using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Dialogs;

namespace EscMark.Workbench.Input.Pointer;

/// <summary>
/// Thin pointer router managing the active <see cref="IActiveDrag"/> strategy and ordered <see cref="IPointerRegion"/> chain.
/// </summary>
internal sealed class PointerRouter
{
    private readonly Workbench _workbench;
    private readonly DocumentPointerRegion _documentRegion;
    private readonly IPointerRegion[] _regions;
    private IActiveDrag? _activeDrag;

    /// <summary>Creates a pointer router bound to <paramref name="workbench"/>.</summary>
    public PointerRouter(Workbench workbench)
    {
        ArgumentNullException.ThrowIfNull(workbench);
        _workbench = workbench;
        var chromeRegion = new ChromePointerRegion(workbench);
        _documentRegion = new DocumentPointerRegion(workbench);
        _regions = [chromeRegion, _documentRegion];
    }

    /// <summary>Handles a primary pointer press event.</summary>
    public void HandlePointerDown(InputEvent.PointerDown down)
    {
        for (int i = 0; i < _regions.Length; i++)
        {
            if (_regions[i].TryPointerDown(down, out IActiveDrag? startedDrag))
            {
                _activeDrag = startedDrag;
                return;
            }
        }
    }

    /// <summary>Handles a secondary (right-click) pointer press event.</summary>
    public void HandleSecondaryPointerDown(InputEvent.SecondaryPointerDown down)
    {
        for (int i = 0; i < _regions.Length; i++)
        {
            if (_regions[i].TrySecondaryPointerDown(down))
            {
                return;
            }
        }
    }

    /// <summary>Handles a middle (wheel-click) pointer press event.</summary>
    public void HandleMiddlePointerDown(InputEvent.MiddlePointerDown down)
    {
        for (int i = 0; i < _regions.Length; i++)
        {
            if (_regions[i].TryMiddlePointerDown(down))
            {
                return;
            }
        }
    }

    /// <summary>Handles a pointer move event.</summary>
    public void HandlePointerMoved(InputEvent.PointerMoved moved)
    {
        if (_activeDrag is not null && moved.PrimaryButtonHeld)
        {
            _activeDrag.OnMove(moved.X, moved.Y);
            return;
        }

        UpdateHoverState(moved.X, moved.Y);
    }

    /// <summary>Handles a primary pointer release event.</summary>
    public void HandlePointerUp(InputEvent.PointerUp up)
    {
        IActiveDrag? finished = _activeDrag;
        _activeDrag = null;
        finished?.OnUp(up.X, up.Y);
    }

    /// <summary>Handles a mouse wheel event.</summary>
    public void HandleWheel(InputEvent.MouseWheel wheel)
    {
        if (_workbench.Chrome.IsPreviewWidthPopupOpen || _workbench.Chrome.IsAppearancePopupOpen || _workbench.Chrome.OpenMenuId is not null)
        {
            return;
        }

        if (_workbench.Dialogs.Overlay is ActiveOverlay.ImageViewer)
        {
            if (MathF.Abs(wheel.DeltaLines) > 0.001f)
            {
                float factor = MathF.Pow(1.18f, wheel.DeltaLines);
                _workbench.ZoomImageViewer(factor, wheel.X, wheel.Y);
            }

            return;
        }

        if (_workbench.Dialogs.Overlay is ActiveOverlay.Help)
        {
            _workbench.Dialogs.ScrollHelp(-(int)MathF.Round(wheel.DeltaLines * 2f));
            _workbench.IsRepaintRequired = true;
            return;
        }

        _documentRegion.HandleWheel(wheel);
    }

    /// <summary>Recomputes hover state and cursor shape at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public void UpdateHoverState(int x, int y)
    {
        for (int i = 0; i < _regions.Length; i++)
        {
            if (_regions[i].TryResolveHover(x, y, out HoverState hover, out PointerCursor cursor))
            {
                _workbench.UpdateHover(hover, cursor);
                return;
            }
        }

        _workbench.UpdateHover(HoverState.Empty, PointerCursor.Arrow);
    }
}
