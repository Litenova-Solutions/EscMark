using EscMark.Linux.Abstractions;
using EscMark.Markdown.Abstractions.Styling;

namespace EscMark.Linux.Graphics;

/// <summary>
/// Emits crisp pixel-aligned rectangles for Unicode box-drawing characters so tables and code boxes have zero gaps.
/// </summary>
internal sealed class BoxDrawingGeometry
{
    /// <summary>
    /// Attempts to emit geometry for <paramref name="codePoint"/> into <paramref name="batch"/>.
    /// </summary>
    /// <param name="batch">Target GPU frame batch.</param>
    /// <param name="codePoint">Unicode scalar value to inspect.</param>
    /// <param name="x">Cell left coordinate in physical pixels.</param>
    /// <param name="y">Cell top coordinate in physical pixels.</param>
    /// <param name="w">Cell width in physical pixels.</param>
    /// <param name="h">Cell height in physical pixels.</param>
    /// <param name="color">Stroke color.</param>
    /// <param name="heavy">Whether to use heavier classic terminal strokes.</param>
    public bool TryAddGlyph(IGpuFrameBatch batch, uint codePoint, float x, float y, int w, int h, RgbaColor color, bool heavy)
    {
        float stroke = heavy
            ? Math.Max(2f, MathF.Round(w / 5.5f))
            : Math.Max(1f, MathF.Round(w / 9f));
        float doubleGap = Math.Max(1f, MathF.Round(stroke * 0.9f));
        float midX = MathF.Floor(x + ((w - stroke) * 0.5f));
        float midY = MathF.Floor(y + ((h - stroke) * 0.5f));
        float rightLen = (x + w) - midX;
        float bottomLen = (y + h) - midY;

        switch (codePoint)
        {
            case '─':
                batch.AddRect(x, midY, w, stroke, color);
                return true;
            case '│':
                batch.AddRect(midX, y, stroke, h, color);
                return true;
            case '┌':
                batch.AddRect(midX, midY, rightLen, stroke, color);
                batch.AddRect(midX, midY, stroke, bottomLen, color);
                return true;
            case '┐':
                batch.AddRect(x, midY, (midX - x) + stroke, stroke, color);
                batch.AddRect(midX, midY, stroke, bottomLen, color);
                return true;
            case '└':
                batch.AddRect(midX, midY, rightLen, stroke, color);
                batch.AddRect(midX, y, stroke, (midY - y) + stroke, color);
                return true;
            case '┘':
                batch.AddRect(x, midY, (midX - x) + stroke, stroke, color);
                batch.AddRect(midX, y, stroke, (midY - y) + stroke, color);
                return true;
            case '├':
                batch.AddRect(midX, y, stroke, h, color);
                batch.AddRect(midX, midY, rightLen, stroke, color);
                return true;
            case '┤':
                batch.AddRect(midX, y, stroke, h, color);
                batch.AddRect(x, midY, (midX - x) + stroke, stroke, color);
                return true;
            case '┬':
                batch.AddRect(x, midY, w, stroke, color);
                batch.AddRect(midX, midY, stroke, bottomLen, color);
                return true;
            case '┴':
                batch.AddRect(x, midY, w, stroke, color);
                batch.AddRect(midX, y, stroke, (midY - y) + stroke, color);
                return true;
            case '┼':
                batch.AddRect(x, midY, w, stroke, color);
                batch.AddRect(midX, y, stroke, h, color);
                return true;
            case '═':
                batch.AddRect(x, midY - doubleGap, w, stroke, color);
                batch.AddRect(x, midY + doubleGap, w, stroke, color);
                return true;
            case '╞':
                batch.AddRect(midX, y, stroke, h, color);
                batch.AddRect(midX, midY - doubleGap, rightLen, stroke, color);
                batch.AddRect(midX, midY + doubleGap, rightLen, stroke, color);
                return true;
            case '╡':
                batch.AddRect(midX, y, stroke, h, color);
                batch.AddRect(x, midY - doubleGap, (midX - x) + stroke, stroke, color);
                batch.AddRect(x, midY + doubleGap, (midX - x) + stroke, stroke, color);
                return true;
            case '╪':
                batch.AddRect(midX, y, stroke, h, color);
                batch.AddRect(x, midY - doubleGap, w, stroke, color);
                batch.AddRect(x, midY + doubleGap, w, stroke, color);
                return true;
            case '▎':
                batch.AddRect(x + 1, y, Math.Max(2f, stroke * 2.5f), h, color);
                return true;
            default:
                return false;
        }
    }
}
