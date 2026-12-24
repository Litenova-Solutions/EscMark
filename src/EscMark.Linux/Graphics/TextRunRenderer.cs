using System.Runtime.CompilerServices;
using EscMark.Linux.Abstractions;
using EscMark.Linux.Typography;
using EscMark.Markdown.Abstractions.Styling;
using EscMark.Workbench.Abstractions.Theming;

namespace EscMark.Linux.Graphics;

/// <summary>
/// Renders monospace text runs and gutter line numbers into a frame batch with heading scaling, box-drawing dispatch, inline-code pills, and text decorations.
/// </summary>
internal sealed class TextRunRenderer
{
    private readonly BoxDrawingGeometry _boxDrawing;

    /// <summary>Creates a text run renderer with the supplied box-drawing geometry helper.</summary>
    /// <param name="boxDrawing">Box-drawing glyph geometry emitter.</param>
    public TextRunRenderer(BoxDrawingGeometry boxDrawing)
    {
        ArgumentNullException.ThrowIfNull(boxDrawing);
        _boxDrawing = boxDrawing;
    }

    /// <summary>Draws right-aligned, smaller, softer gutter line numbers.</summary>
    /// <param name="batch">Target GPU frame batch.</param>
    /// <param name="atlas">Glyph atlas supplying gutter glyphs.</param>
    /// <param name="lineNumber">One-based line number to render.</param>
    /// <param name="rightEdgeX">Right alignment edge in physical pixels.</param>
    /// <param name="cellTopY">Top of the host line cell.</param>
    /// <param name="color">Text color.</param>
    public void DrawGutterNumber(
        IGpuFrameBatch batch,
        GlyphAtlas atlas,
        int lineNumber,
        float rightEdgeX,
        float cellTopY,
        RgbaColor color)
    {
        Span<char> digits = stackalloc char[12];
        if (!lineNumber.TryFormat(digits, out int len))
        {
            return;
        }

        FontSet fonts = atlas.Fonts;
        int gw = fonts.GutterCellWidthPx;
        int baselineY = (int)cellTopY + fonts.GutterBaselineOffsetPx;
        float x = rightEdgeX - (len * gw);

        for (int i = 0; i < len; i++)
        {
            GlyphEntry glyph = atlas.GetOrRasterize(FontStyleVariant.Gutter, digits[i]);
            if (glyph.Width > 0 && glyph.Height > 0)
            {
                batch.AddGlyph(x + glyph.BearingX, baselineY - glyph.BearingY, glyph, color);
            }

            x += gw;
        }
    }

    /// <summary>Draws left-aligned text using the smaller gutter font variant.</summary>
    /// <param name="batch">Target GPU frame batch.</param>
    /// <param name="atlas">Glyph atlas supplying gutter glyphs.</param>
    /// <param name="text">Text span to render.</param>
    /// <param name="startX">Starting X coordinate in physical pixels.</param>
    /// <param name="cellTopY">Top of the host line cell.</param>
    /// <param name="color">Text color.</param>
    public void DrawSmallText(
        IGpuFrameBatch batch,
        GlyphAtlas atlas,
        ReadOnlySpan<char> text,
        float startX,
        float cellTopY,
        RgbaColor color)
    {
        if (text.IsEmpty)
        {
            return;
        }

        FontSet fonts = atlas.Fonts;
        int gw = fonts.GutterCellWidthPx;
        int baselineY = (int)cellTopY + fonts.GutterBaselineOffsetPx;
        float x = startX;

        for (int i = 0; i < text.Length; i++)
        {
            uint codePoint = ReadNextCodePoint(text, ref i);
            if (codePoint == ' ')
            {
                x += gw;
                continue;
            }

            GlyphEntry glyph = atlas.GetOrRasterize(FontStyleVariant.Gutter, codePoint);
            if (glyph.Width > 0 && glyph.Height > 0)
            {
                batch.AddGlyph(x + glyph.BearingX, baselineY - glyph.BearingY, glyph, color);
            }

            x += gw;
        }
    }

    /// <summary>
    /// Draws a single monospace string run with optional heading scaling, box-drawing primitives, inline-code pills, underline, and strikethrough.
    /// </summary>
    /// <param name="batch">Target GPU frame batch.</param>
    /// <param name="atlas">Glyph atlas supplying glyph metrics and UVs.</param>
    /// <param name="text">Text span to draw.</param>
    /// <param name="startX">Starting X coordinate in physical pixels.</param>
    /// <param name="cellTopY">Top Y coordinate of the cell in physical pixels.</param>
    /// <param name="style">Foreground, background, and decoration flags.</param>
    /// <param name="palette">Active color palette.</param>
    /// <param name="suppressBackground">When true, skips drawing the span background fill.</param>
    /// <param name="scaledHeadingLevel">Optional heading scale level (1 to 3).</param>
    /// <param name="overrideLineHeightPx">Optional line height override in physical pixels.</param>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public float DrawTextRun(
        IGpuFrameBatch batch,
        GlyphAtlas atlas,
        ReadOnlySpan<char> text,
        float startX,
        float cellTopY,
        TextStyle style,
        ColorPalette palette,
        bool suppressBackground = false,
        byte scaledHeadingLevel = 0,
        int overrideLineHeightPx = 0)
    {
        ResolveMetrics(atlas.Fonts, style.Flags, scaledHeadingLevel, overrideLineHeightPx, out int cellW, out int cellH, out int baselineOffset, out FontStyleVariant variant);
        int baselineY = (int)cellTopY + baselineOffset;

        RgbaColor fg = palette[style.Foreground];
        RgbaColor? bg = suppressBackground
            ? null
            : (style.Background is { } bgSlot ? palette[bgSlot] : null);
        if (style.Flags.HasFlag(TextStyleFlags.Reversed))
        {
            RgbaColor effectiveBg = bg ?? palette[ColorSlot.Background];
            (fg, bg) = (effectiveBg, fg);
        }

        if (bg is { } fillBg && text.Length > 0)
        {
            DrawRunBackground(batch, startX, cellTopY, text.Length * cellW, cellH, style.Background, fillBg, palette);
        }

        float endX = EmitRunGlyphs(batch, atlas, text, startX, cellTopY, baselineY, cellW, cellH, variant, fg);
        DrawDecorations(batch, style.Flags, startX, endX - startX, cellTopY, baselineY, cellH, fg);
        return endX;
    }

    private static void ResolveMetrics(
        FontSet fonts,
        TextStyleFlags flags,
        byte scaledHeadingLevel,
        int overrideLineHeightPx,
        out int cellWidth,
        out int cellHeight,
        out int baselineOffset,
        out FontStyleVariant variant)
    {
        cellHeight = overrideLineHeightPx > 0 ? overrideLineHeightPx : fonts.CellHeightPx;
        if (scaledHeadingLevel is >= 1 and <= 3)
        {
            HeadingMetrics hm = fonts.GetHeadingMetrics(scaledHeadingLevel);
            cellWidth = hm.CellWidthPx;
            baselineOffset = hm.AscenderPx + (scaledHeadingLevel is 1 or 2 ? 2 : 1);
            variant = (FontStyleVariant)((int)FontStyleVariant.Heading1 + (scaledHeadingLevel - 1));
            return;
        }

        cellWidth = fonts.CellWidthPx;
        baselineOffset = fonts.AscenderPx;
        variant = flags.ToFontVariant();
    }

    private float EmitRunGlyphs(
        IGpuFrameBatch batch,
        GlyphAtlas atlas,
        ReadOnlySpan<char> text,
        float startX,
        float cellTopY,
        int baselineY,
        int cellW,
        int cellH,
        FontStyleVariant variant,
        RgbaColor fg)
    {
        float x = startX;
        for (int i = 0; i < text.Length; i++)
        {
            uint codePoint = ReadNextCodePoint(text, ref i);
            if (codePoint == ' ')
            {
                x += cellW;
                continue;
            }

            if (_boxDrawing.TryAddGlyph(batch, codePoint, x, cellTopY, cellW, cellH, fg, batch.HeavyBoxDrawing))
            {
                x += cellW;
                continue;
            }

            GlyphEntry glyph = atlas.GetOrRasterize(variant, codePoint);
            if (glyph.Width > 0 && glyph.Height > 0)
            {
                batch.AddGlyph(x + glyph.BearingX, baselineY - glyph.BearingY, glyph, fg);
            }

            x += cellW;
        }

        return x;
    }

    private static uint ReadNextCodePoint(ReadOnlySpan<char> text, ref int index)
    {
        if (char.IsHighSurrogate(text[index]) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
        {
            uint scalar = (uint)char.ConvertToUtf32(text[index], text[index + 1]);
            index++;
            return scalar;
        }

        return text[index];
    }

    private static void DrawDecorations(
        IGpuFrameBatch batch,
        TextStyleFlags flags,
        float startX,
        float runWidth,
        float cellTopY,
        int baselineY,
        int cellH,
        RgbaColor fg)
    {
        if (runWidth <= 0f)
        {
            return;
        }

        float thickness = Math.Max(1f, cellH / 16f);
        if (flags.HasFlag(TextStyleFlags.Underline))
        {
            batch.AddRect(startX, baselineY + 2, runWidth, thickness, fg);
        }

        if (flags.HasFlag(TextStyleFlags.Strikethrough))
        {
            batch.AddRect(startX, cellTopY + (cellH * 0.50f), runWidth, thickness, fg);
        }
    }

    private static void DrawRunBackground(
        IGpuFrameBatch batch,
        float startX,
        float cellTopY,
        float width,
        int cellH,
        ColorSlot? bgSlot,
        RgbaColor fillBg,
        ColorPalette palette)
    {
        if (bgSlot != ColorSlot.Surface)
        {
            batch.AddRect(startX, cellTopY, width, cellH, fillBg);
            return;
        }

        float pillX = startX - 1f;
        float pillY = cellTopY + 2f;
        float pillW = width + 2f;
        float pillH = Math.Max(8f, cellH - 4f);
        batch.AddRect(pillX, pillY, pillW, pillH, fillBg.WithAlpha(210));
        RgbaColor edge = palette[ColorSlot.Border].WithAlpha(165);
        batch.AddRect(pillX, pillY, pillW, 1f, edge);
        batch.AddRect(pillX, pillY + pillH - 1f, pillW, 1f, edge);
        batch.AddRect(pillX, pillY, 1f, pillH, edge);
        batch.AddRect(pillX + pillW - 1f, pillY, 1f, pillH, edge);
    }
}
