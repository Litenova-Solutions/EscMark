using EscMark.Linux.Interop;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Linux.Graphics;

/// <summary>
/// Zero-allocation RAII scope that sets an SDL2 render clip rectangle and restores the unclipped state on disposal.
/// </summary>
internal unsafe ref struct ClipScope
{
    private nint _renderer;

    private ClipScope(nint renderer, PaneRect rect)
    {
        _renderer = renderer;
        SdlBindings.SdlRect clip = new()
        {
            X = rect.X,
            Y = rect.Y,
            W = Math.Max(1, rect.Width),
            H = Math.Max(1, rect.Height),
        };
        SdlBindings.RenderSetClipRect(renderer, &clip);
    }

    /// <summary>Enters a clip region on <paramref name="renderer"/> covering <paramref name="rect"/>.</summary>
    /// <param name="renderer">Native SDL2 renderer handle.</param>
    /// <param name="rect">Target clip rectangle in physical pixels.</param>
    public static ClipScope Enter(nint renderer, PaneRect rect) => new(renderer, rect);

    /// <summary>Enters a clip region on <paramref name="ctx"/> covering <paramref name="rect"/>.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="rect">Target clip rectangle in physical pixels.</param>
    public static ClipScope Enter(PaintContext ctx, PaneRect rect) => new(ctx.Renderer, rect);

    /// <summary>Clears the active SDL2 render clip rectangle.</summary>
    public void Dispose()
    {
        if (_renderer != 0)
        {
            SdlBindings.RenderSetClipRect(_renderer, null);
            _renderer = 0;
        }
    }
}
