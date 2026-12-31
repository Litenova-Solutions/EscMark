using System.Globalization;

namespace EscMark.Diagrams.Abstractions;

/// <summary>
/// Represents an sRGB color with an optional alpha channel for SVG diagram rendering.
/// </summary>
/// <param name="Red">The red channel intensity from 0 to 255.</param>
/// <param name="Green">The green channel intensity from 0 to 255.</param>
/// <param name="Blue">The blue channel intensity from 0 to 255.</param>
/// <param name="Alpha">The alpha channel opacity from 0 (transparent) to 255 (opaque).</param>
public readonly record struct DiagramColor(byte Red, byte Green, byte Blue, byte Alpha = 255)
{
    /// <summary>
    /// Formats the color as a 6-digit hexadecimal SVG color string (<c>#RRGGBB</c>).
    /// </summary>
    /// <returns>The uppercase hexadecimal color string without alpha.</returns>
    public string ToSvgHex()
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"#{Red:X2}{Green:X2}{Blue:X2}");
    }

    /// <summary>
    /// Formats the color as an SVG <c>rgba(r, g, b, a)</c> string using invariant culture.
    /// </summary>
    /// <returns>The formatted SVG rgba string.</returns>
    public string ToSvgRgba()
    {
        var opacity = Alpha / 255.0;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"rgba({Red}, {Green}, {Blue}, {opacity:0.###})");
    }

    /// <summary>
    /// Returns a copy of this color with the specified alpha channel value.
    /// </summary>
    /// <param name="alpha">The new alpha channel value from 0 to 255.</param>
    /// <returns>A color with the same RGB channels and the supplied alpha.</returns>
    public DiagramColor WithAlpha(byte alpha)
    {
        return new DiagramColor(Red, Green, Blue, alpha);
    }

    /// <summary>
    /// Linearly blends this color toward <paramref name="other"/> by <paramref name="amount"/> in [0, 1].
    /// </summary>
    /// <param name="other">The target color to blend toward.</param>
    /// <param name="amount">The interpolation factor clamped to [0, 1].</param>
    /// <returns>The blended color.</returns>
    public DiagramColor Blend(DiagramColor other, double amount)
    {
        var t = Math.Clamp(amount, 0.0, 1.0);
        var inv = 1.0 - t;
        return new DiagramColor(
            (byte)Math.Round((Red * inv) + (other.Red * t)),
            (byte)Math.Round((Green * inv) + (other.Green * t)),
            (byte)Math.Round((Blue * inv) + (other.Blue * t)),
            (byte)Math.Round((Alpha * inv) + (other.Alpha * t)));
    }
}
