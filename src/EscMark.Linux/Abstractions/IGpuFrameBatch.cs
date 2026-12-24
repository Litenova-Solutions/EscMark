using EscMark.Linux.Graphics;
using EscMark.Linux.Typography;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Theming;

namespace EscMark.Linux.Abstractions;

/// <summary>
/// Per-frame GPU batching surface for solid rectangles, textured quads, rounded boxes, glyphs, and text runs.
/// </summary>
internal interface IGpuFrameBatch
{
    /// <summary>When <see langword="true"/>, box-drawing primitives use heavier classic terminal strokes.</summary>
    bool HeavyBoxDrawing { get; set; }

    /// <summary>Clears pending geometry without freeing backing arrays.</summary>
    void Reset();

    /// <summary>Queues a solid RGBA rectangle.</summary>
    /// <param name="x">Left coordinate in physical pixels.</param>
    /// <param name="y">Top coordinate in physical pixels.</param>
    /// <param name="w">Width in physical pixels.</param>
    /// <param name="h">Height in physical pixels.</param>
    /// <param name="color">Fill color.</param>
    void AddRect(float x, float y, float w, float h, RgbaColor color);

    /// <summary>Queues a solid RGBA rectangle from a <see cref="PaneRect"/>.</summary>
    /// <param name="rect">Target rectangle in physical pixels.</param>
    /// <param name="color">Fill color.</param>
    void AddRect(PaneRect rect, RgbaColor color);

    /// <summary>Queues a textured quad with arbitrary UV orientation.</summary>
    /// <param name="x0">Left coordinate.</param>
    /// <param name="y0">Top coordinate.</param>
    /// <param name="x1">Right coordinate.</param>
    /// <param name="y1">Bottom coordinate.</param>
    /// <param name="u0">Left texture coordinate.</param>
    /// <param name="v0">Top texture coordinate.</param>
    /// <param name="u1">Right texture coordinate.</param>
    /// <param name="v1">Bottom texture coordinate.</param>
    /// <param name="color">Tint color.</param>
    void AddTexturedQuad(float x0, float y0, float x1, float y1, float u0, float v0, float u1, float v1, RgbaColor color);

    /// <summary>Queues an anti-aliased rounded rectangle using pre-baked atlas corner masks.</summary>
    /// <param name="x">Left coordinate.</param>
    /// <param name="y">Top coordinate.</param>
    /// <param name="w">Width.</param>
    /// <param name="h">Height.</param>
    /// <param name="radius">Corner radius preset.</param>
    /// <param name="color">Fill color.</param>
    void AddRoundedRect(float x, float y, float w, float h, CornerRadiusKind radius, RgbaColor color);

    /// <summary>Queues a crisp 1px anti-aliased rounded outline border.</summary>
    /// <param name="x">Left coordinate.</param>
    /// <param name="y">Top coordinate.</param>
    /// <param name="w">Width.</param>
    /// <param name="h">Height.</param>
    /// <param name="radius">Corner radius preset.</param>
    /// <param name="color">Border color.</param>
    void AddRoundedBorder(float x, float y, float w, float h, CornerRadiusKind radius, RgbaColor color);

    /// <summary>Queues a textured glyph quad from the bound atlas.</summary>
    /// <param name="x">Left coordinate in physical pixels.</param>
    /// <param name="y">Top coordinate in physical pixels.</param>
    /// <param name="glyph">Atlas entry to draw.</param>
    /// <param name="color">Foreground tint color.</param>
    void AddGlyph(float x, float y, GlyphEntry glyph, RgbaColor color);

    /// <summary>Draws right-aligned, smaller, softer gutter line numbers.</summary>
    /// <param name="lineNumber">One-based line number to render.</param>
    /// <param name="rightEdgeX">Right alignment edge in physical pixels.</param>
    /// <param name="cellTopY">Top of the host line cell.</param>
    /// <param name="color">Text color.</param>
    void DrawGutterNumber(int lineNumber, float rightEdgeX, float cellTopY, RgbaColor color);

    /// <summary>Draws left-aligned text using the smaller gutter font variant.</summary>
    /// <param name="text">Text span to render.</param>
    /// <param name="startX">Starting X coordinate in physical pixels.</param>
    /// <param name="cellTopY">Top of the host line cell.</param>
    /// <param name="color">Text color.</param>
    void DrawSmallText(ReadOnlySpan<char> text, float startX, float cellTopY, RgbaColor color);

    /// <summary>
    /// Draws a monospace string run with optional heading scaling, pixel-aligned box-drawing primitives, inline-code pills, underline, and strikethrough.
    /// </summary>
    /// <param name="text">Text span to draw.</param>
    /// <param name="startX">Starting X coordinate in physical pixels.</param>
    /// <param name="cellTopY">Top Y coordinate of the cell in physical pixels.</param>
    /// <param name="style">Foreground, background, and decoration flags.</param>
    /// <param name="palette">Active color palette.</param>
    /// <param name="suppressBackground">When true, skips drawing the span background fill.</param>
    /// <param name="scaledHeadingLevel">Optional heading scale level (1 to 3).</param>
    /// <param name="overrideLineHeightPx">Optional line height override in physical pixels.</param>
    float DrawTextRun(
        ReadOnlySpan<char> text,
        float startX,
        float cellTopY,
        TextStyle style,
        ColorPalette palette,
        bool suppressBackground = false,
        byte scaledHeadingLevel = 0,
        int overrideLineHeightPx = 0);

    /// <summary>Submits all queued rectangles and glyphs to the bound renderer.</summary>
    void Flush();
}
