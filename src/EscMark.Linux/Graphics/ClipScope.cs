using EscMark.Linux.Abstractions.Rendering;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Linux.Graphics;

/// <summary>
/// Zero-allocation RAII scope that sets a render clip rectangle and restores the unclipped state on disposal.
/// </summary>
internal ref struct ClipScope
{
    private IRenderTarget? _target;

    private ClipScope(IRenderTarget target, PaneRect rect)
    {
        _target = target;
        target.SetClipRect(rect);
    }

    /// <summary>Enters a clip region on <paramref name="target"/> covering <paramref name="rect"/>.</summary>
    /// <param name="target">Active render target.</param>
    /// <param name="rect">Target clip rectangle in physical pixels.</param>
    public static ClipScope Enter(IRenderTarget target, PaneRect rect) => new(target, rect);

    /// <summary>Enters a clip region on <paramref name="ctx"/> covering <paramref name="rect"/>.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="rect">Target clip rectangle in physical pixels.</param>
    public static ClipScope Enter(PaintContext ctx, PaneRect rect) => new(ctx.RenderTarget, rect);

    /// <summary>Clears the active render clip rectangle.</summary>
    public void Dispose()
    {
        if (_target is not null)
        {
            _target.SetClipRect(null);
            _target = null;
        }
    }
}
