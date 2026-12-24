using EscMark.Linux.Graphics;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Linux.Abstractions;

/// <summary>
/// Polymorphic painter for a single workbench pane region.
/// </summary>
internal interface IPanePainter
{
    /// <summary>Paints the pane contents within <paramref name="rect"/>.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="rect">Pane bounding rectangle in physical pixels.</param>
    void Paint(PaintContext ctx, PaneRect rect);
}
