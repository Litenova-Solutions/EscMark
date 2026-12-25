using EscMark.Linux.Abstractions.Rendering;
using EscMark.Linux.Typography;
using EscMark.Workbench.Abstractions;

namespace EscMark.Linux.Abstractions;

/// <summary>
/// Renders a complete frame from an <see cref="IWorkbench"/> aggregate root onto an <see cref="IRenderTarget"/> surface.
/// </summary>
internal interface ISurfacePainter
{
    /// <summary>Paints a complete frame of <paramref name="workbench"/> onto <paramref name="target"/>.</summary>
    /// <param name="target">Active backend render target.</param>
    /// <param name="atlas">Glyph, corner mask, and icon atlas.</param>
    /// <param name="workbench">Open workbench aggregate root.</param>
    void Paint(IRenderTarget target, GlyphAtlas atlas, IWorkbench workbench);
}
