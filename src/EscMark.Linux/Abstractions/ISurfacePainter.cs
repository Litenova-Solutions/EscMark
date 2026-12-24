using EscMark.Linux.Typography;
using EscMark.Workbench.Abstractions;

namespace EscMark.Linux.Abstractions;

/// <summary>
/// Renders a complete frame from an <see cref="IWorkbench"/> aggregate root onto a native SDL2 renderer surface.
/// </summary>
internal interface ISurfacePainter
{
    /// <summary>Paints a complete frame of <paramref name="workbench"/> onto <paramref name="renderer"/>.</summary>
    /// <param name="renderer">Native SDL2 renderer handle.</param>
    /// <param name="atlas">Glyph, corner mask, and icon atlas.</param>
    /// <param name="workbench">Open workbench aggregate root.</param>
    void Paint(nint renderer, GlyphAtlas atlas, IWorkbench workbench);
}
