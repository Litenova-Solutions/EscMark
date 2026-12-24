using EscMark.Linux.Graphics;
using EscMark.Workbench.Abstractions.Views.Dialogs;

namespace EscMark.Linux.Abstractions;

/// <summary>
/// Polymorphic painter responsible for rendering one or more <see cref="ActiveOverlay"/> modal variants.
/// </summary>
internal interface IModalPainter
{
    /// <summary>Returns whether this painter handles <paramref name="overlay"/>.</summary>
    /// <param name="overlay">Active modal overlay instance.</param>
    bool CanPaint(ActiveOverlay overlay);

    /// <summary>Paints <paramref name="overlay"/> using <paramref name="ctx"/>.</summary>
    /// <param name="ctx">Current frame paint context.</param>
    /// <param name="overlay">Active modal overlay instance.</param>
    void Paint(PaintContext ctx, ActiveOverlay overlay);
}
