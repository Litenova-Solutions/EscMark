using EscMark.Workbench.Abstractions.Views.Chrome;

namespace EscMark.Linux.Abstractions;

/// <summary>
/// Rasterizes monochrome UI icons into ARGB8888 pixel buffers for upload to the glyph atlas.
/// </summary>
internal interface ISdfIconRasterizer
{
    /// <summary>
    /// Rasterizes <paramref name="icon"/> into <paramref name="destination"/> as <paramref name="size"/> x <paramref name="size"/> ARGB8888 white-alpha pixels.
    /// </summary>
    /// <param name="icon">Icon identifier to rasterize.</param>
    /// <param name="size">Square output dimension in physical pixels.</param>
    /// <param name="destination">Target ARGB8888 pixel buffer.</param>
    void Rasterize(ChromeIcon icon, int size, uint[] destination);
}
