using EscMark.Linux.Abstractions;
using EscMark.Linux.Graphics;
using EscMark.Workbench.Abstractions.Views.Dialogs;

namespace EscMark.Linux.Dialogs;

/// <summary>
/// Dispatches the active <see cref="ActiveOverlay"/> polymorphically to the first matching <see cref="IModalPainter"/>.
/// </summary>
internal sealed class OverlayHostPainter
{
    private readonly IReadOnlyList<IModalPainter> _painters;

    /// <summary>Creates an overlay host painter with explicit modal painter strategies.</summary>
    /// <param name="painters">Registered modal dialog painters.</param>
    public OverlayHostPainter(IReadOnlyList<IModalPainter> painters)
    {
        ArgumentNullException.ThrowIfNull(painters);
        _painters = painters;
    }

    /// <summary>Paints the currently active modal overlay.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    public void Paint(PaintContext ctx)
    {
        ActiveOverlay overlay = ctx.Dialogs.Overlay;
        for (int i = 0; i < _painters.Count; i++)
        {
            if (_painters[i].CanPaint(overlay))
            {
                _painters[i].Paint(ctx, overlay);
                return;
            }
        }
    }
}
