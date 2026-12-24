using EscMark.Linux.Typography;
using EscMark.Markdown.Abstractions.Styling;

namespace EscMark.Linux.Graphics;

/// <summary>
/// Emits anti-aliased filled and stroked rounded rectangles into solid and textured vertex buffers using atlas corner masks.
/// </summary>
internal sealed class RoundedBoxGeometry
{
    /// <summary>Queues a filled rounded rectangle using pre-baked atlas corner masks.</summary>
    /// <param name="solid">Destination buffer for interior solid quads.</param>
    /// <param name="textured">Destination buffer for mirrored corner mask quads.</param>
    /// <param name="atlas">Glyph atlas supplying rounded corner masks.</param>
    /// <param name="x">Left coordinate.</param>
    /// <param name="y">Top coordinate.</param>
    /// <param name="w">Width.</param>
    /// <param name="h">Height.</param>
    /// <param name="radius">Corner radius preset.</param>
    /// <param name="color">Fill color.</param>
    public void AddRoundedRect(
        VertexBuffer solid,
        VertexBuffer textured,
        GlyphAtlas atlas,
        float x,
        float y,
        float w,
        float h,
        CornerRadiusKind radius,
        RgbaColor color)
    {
        if (w <= 0f || h <= 0f || color.Alpha == 0)
        {
            return;
        }

        GlyphEntry corner = radius == CornerRadiusKind.Island ? atlas.IslandCornerFill : atlas.PillCornerFill;
        float r = MathF.Min(corner.Width, MathF.Min(w * 0.5f, h * 0.5f));

        solid.AddSolidQuad(x + r, y, w - (r * 2f), h, color);
        solid.AddSolidQuad(x, y + r, r, h - (r * 2f), color);
        solid.AddSolidQuad(x + w - r, y + r, r, h - (r * 2f), color);

        EmitMirroredCorners(textured, x, y, w, h, r, corner, color);
    }

    /// <summary>Queues a crisp 1px anti-aliased rounded outline border.</summary>
    /// <param name="solid">Destination buffer for straight edge quads.</param>
    /// <param name="textured">Destination buffer for mirrored corner stroke quads.</param>
    /// <param name="atlas">Glyph atlas supplying rounded corner masks.</param>
    /// <param name="x">Left coordinate.</param>
    /// <param name="y">Top coordinate.</param>
    /// <param name="w">Width.</param>
    /// <param name="h">Height.</param>
    /// <param name="radius">Corner radius preset.</param>
    /// <param name="color">Border color.</param>
    public void AddRoundedBorder(
        VertexBuffer solid,
        VertexBuffer textured,
        GlyphAtlas atlas,
        float x,
        float y,
        float w,
        float h,
        CornerRadiusKind radius,
        RgbaColor color)
    {
        if (w <= 0f || h <= 0f || color.Alpha == 0)
        {
            return;
        }

        GlyphEntry corner = radius == CornerRadiusKind.Island ? atlas.IslandCornerStroke : atlas.PillCornerStroke;
        float r = MathF.Min(corner.Width, MathF.Min(w * 0.5f, h * 0.5f));

        solid.AddSolidQuad(x + r, y, w - (r * 2f), 1f, color);
        solid.AddSolidQuad(x + r, y + h - 1f, w - (r * 2f), 1f, color);
        solid.AddSolidQuad(x, y + r, 1f, h - (r * 2f), color);
        solid.AddSolidQuad(x + w - 1f, y + r, 1f, h - (r * 2f), color);

        EmitMirroredCorners(textured, x, y, w, h, r, corner, color);
    }

    private static void EmitMirroredCorners(
        VertexBuffer textured,
        float x,
        float y,
        float w,
        float h,
        float r,
        GlyphEntry corner,
        RgbaColor color)
    {
        textured.AddTexturedQuad(x, y, x + r, y + r, corner.U0, corner.V0, corner.U1, corner.V1, color);
        textured.AddTexturedQuad(x + w - r, y, x + w, y + r, corner.U1, corner.V0, corner.U0, corner.V1, color);
        textured.AddTexturedQuad(x, y + h - r, x + r, y + h, corner.U0, corner.V1, corner.U1, corner.V0, color);
        textured.AddTexturedQuad(x + w - r, y + h - r, x + w, y + h, corner.U1, corner.V1, corner.U0, corner.V0, color);
    }
}
