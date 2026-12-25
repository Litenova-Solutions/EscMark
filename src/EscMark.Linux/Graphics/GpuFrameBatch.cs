using EscMark.Linux.Abstractions;
using EscMark.Linux.Abstractions.Rendering;
using EscMark.Linux.Typography;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Theming;

namespace EscMark.Linux.Graphics;

/// <summary>
/// Batches solid rectangles, textured glyphs, rounded masks, box-drawing primitives, and text runs for GPU submission.
/// </summary>
internal sealed class GpuFrameBatch : IGpuFrameBatch
{
    private readonly VertexBuffer _solidBuffer;
    private readonly VertexBuffer _texturedBuffer;
    private readonly RoundedBoxGeometry _roundedBoxes;
    private readonly TextRunRenderer _textRenderer;
    private IRenderTarget? _renderTarget;
    private GlyphAtlas? _atlas;

    /// <summary>Creates a frame batch with default buffers and geometry collaborators.</summary>
    public GpuFrameBatch()
        : this(new RoundedBoxGeometry(), new TextRunRenderer(new BoxDrawingGeometry()))
    {
    }

    /// <summary>Creates a frame batch with explicit geometry collaborators.</summary>
    /// <param name="roundedBoxes">Rounded rectangle geometry emitter.</param>
    /// <param name="textRenderer">Text run and gutter number renderer.</param>
    public GpuFrameBatch(RoundedBoxGeometry roundedBoxes, TextRunRenderer textRenderer)
    {
        ArgumentNullException.ThrowIfNull(roundedBoxes);
        ArgumentNullException.ThrowIfNull(textRenderer);
        _solidBuffer = new VertexBuffer(1024);
        _texturedBuffer = new VertexBuffer(4096);
        _roundedBoxes = roundedBoxes;
        _textRenderer = textRenderer;
    }

    /// <inheritdoc />
    public bool HeavyBoxDrawing { get; set; }

    /// <summary>Binds the active render target and glyph atlas for the current frame.</summary>
    /// <param name="target">Active backend render target.</param>
    /// <param name="atlas">Active glyph, corner mask, and icon atlas.</param>
    public void BeginFrame(IRenderTarget target, GlyphAtlas atlas)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(atlas);
        _renderTarget = target;
        _atlas = atlas;
        Reset();
    }

    /// <inheritdoc />
    public void Reset()
    {
        _solidBuffer.Reset();
        _texturedBuffer.Reset();
    }

    /// <inheritdoc />
    public void AddRect(float x, float y, float w, float h, RgbaColor color)
        => _solidBuffer.AddSolidQuad(x, y, w, h, color);

    /// <inheritdoc />
    public void AddRect(PaneRect rect, RgbaColor color)
        => _solidBuffer.AddSolidQuad(rect.X, rect.Y, rect.Width, rect.Height, color);

    /// <inheritdoc />
    public void AddTexturedQuad(
        float x0,
        float y0,
        float x1,
        float y1,
        float u0,
        float v0,
        float u1,
        float v1,
        RgbaColor color)
        => _texturedBuffer.AddTexturedQuad(x0, y0, x1, y1, u0, v0, u1, v1, color);

    /// <inheritdoc />
    public void AddRoundedRect(float x, float y, float w, float h, CornerRadiusKind radius, RgbaColor color)
        => _roundedBoxes.AddRoundedRect(_solidBuffer, _texturedBuffer, RequireAtlas(), x, y, w, h, radius, color);

    /// <inheritdoc />
    public void AddRoundedBorder(float x, float y, float w, float h, CornerRadiusKind radius, RgbaColor color)
        => _roundedBoxes.AddRoundedBorder(_solidBuffer, _texturedBuffer, RequireAtlas(), x, y, w, h, radius, color);

    /// <inheritdoc />
    public void AddGlyph(float x, float y, GlyphEntry glyph, RgbaColor color)
    {
        if (glyph.Width <= 0 || glyph.Height <= 0)
        {
            return;
        }

        _texturedBuffer.AddTexturedQuad(
            x,
            y,
            x + glyph.Width,
            y + glyph.Height,
            glyph.U0,
            glyph.V0,
            glyph.U1,
            glyph.V1,
            color);
    }

    /// <inheritdoc />
    public void DrawGutterNumber(int lineNumber, float rightEdgeX, float cellTopY, RgbaColor color)
        => _textRenderer.DrawGutterNumber(this, RequireAtlas(), lineNumber, rightEdgeX, cellTopY, color);

    /// <inheritdoc />
    public void DrawSmallText(ReadOnlySpan<char> text, float startX, float cellTopY, RgbaColor color)
        => _textRenderer.DrawSmallText(this, RequireAtlas(), text, startX, cellTopY, color);

    /// <inheritdoc />
    public float DrawTextRun(
        ReadOnlySpan<char> text,
        float startX,
        float cellTopY,
        TextStyle style,
        ColorPalette palette,
        bool suppressBackground = false,
        byte scaledHeadingLevel = 0,
        int overrideLineHeightPx = 0)
        => _textRenderer.DrawTextRun(
            this,
            RequireAtlas(),
            text,
            startX,
            cellTopY,
            style,
            palette,
            suppressBackground,
            scaledHeadingLevel,
            overrideLineHeightPx);

    /// <inheritdoc />
    public void Flush()
    {
        IRenderTarget target = _renderTarget ?? throw new InvalidOperationException("Call BeginFrame before issuing draw commands on GpuFrameBatch.");
        GlyphAtlas atlas = RequireAtlas();
        _solidBuffer.Flush(target, 0);
        _texturedBuffer.Flush(target, atlas.Texture, atlas.Width, atlas.Height);
    }

    private GlyphAtlas RequireAtlas()
        => _atlas ?? throw new InvalidOperationException("Call BeginFrame before issuing draw commands on GpuFrameBatch.");
}
