using System.Globalization;

namespace EscMark.Markdown.Abstractions.Styling;

/// <summary>
/// An immutable 8-bit RGBA color value.
/// </summary>
/// <param name="Red">The red channel intensity.</param>
/// <param name="Green">The green channel intensity.</param>
/// <param name="Blue">The blue channel intensity.</param>
/// <param name="Alpha">The alpha opacity channel, defaulting to fully opaque.</param>
public readonly record struct RgbaColor(byte Red, byte Green, byte Blue, byte Alpha = 255)
{
    /// <summary>
    /// Returns a copy of this color with the specified alpha value.
    /// </summary>
    /// <param name="alpha">The replacement alpha opacity channel.</param>
    /// <returns>A color with the same RGB channels and the specified alpha.</returns>
    public RgbaColor WithAlpha(byte alpha) => new(Red, Green, Blue, alpha);

    /// <summary>
    /// Blends this color linearly toward <paramref name="target"/> by <paramref name="amount"/> in [0, 1].
    /// </summary>
    /// <param name="target">The color to blend toward.</param>
    /// <param name="amount">The interpolation factor clamped to [0, 1].</param>
    /// <returns>The blended color.</returns>
    public RgbaColor Blend(RgbaColor target, float amount)
    {
        float clamped = Math.Clamp(amount, 0f, 1f);
        float inverse = 1f - clamped;
        return new RgbaColor(
            (byte)MathF.Round((Red * inverse) + (target.Red * clamped)),
            (byte)MathF.Round((Green * inverse) + (target.Green * clamped)),
            (byte)MathF.Round((Blue * inverse) + (target.Blue * clamped)),
            Alpha);
    }

    /// <summary>
    /// Parses a hexadecimal RGB string such as <c>#16171A</c> or <c>16171A</c>.
    /// </summary>
    /// <param name="value">Hexadecimal color text.</param>
    /// <param name="color">Parsed color when this method returns <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when parsing succeeds.</returns>
    public static bool TryParseHex(ReadOnlySpan<char> value, out RgbaColor color)
    {
        ReadOnlySpan<char> trimmed = value.Trim();
        if (trimmed.Length > 0 && trimmed[0] == '#')
        {
            trimmed = trimmed[1..];
        }

        if (trimmed.Length == 6
            && byte.TryParse(trimmed[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte r)
            && byte.TryParse(trimmed[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte g)
            && byte.TryParse(trimmed[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte b))
        {
            color = new RgbaColor(r, g, b);
            return true;
        }

        color = default;
        return false;
    }

    /// <summary>
    /// Parses a comma-separated RGB triplet such as <c>22,23,26</c>.
    /// </summary>
    /// <param name="value">Comma-separated RGB text.</param>
    /// <param name="color">Parsed color when this method returns <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when parsing succeeds.</returns>
    public static bool TryParseCsv(ReadOnlySpan<char> value, out RgbaColor color)
    {
        ReadOnlySpan<char> trimmed = value.Trim();
        int firstComma = trimmed.IndexOf(',');
        if (firstComma <= 0)
        {
            color = default;
            return false;
        }

        ReadOnlySpan<char> rest = trimmed[(firstComma + 1)..];
        int secondComma = rest.IndexOf(',');
        if (secondComma <= 0)
        {
            color = default;
            return false;
        }

        if (byte.TryParse(trimmed[..firstComma].Trim(), CultureInfo.InvariantCulture, out byte r)
            && byte.TryParse(rest[..secondComma].Trim(), CultureInfo.InvariantCulture, out byte g)
            && byte.TryParse(rest[(secondComma + 1)..].Trim(), CultureInfo.InvariantCulture, out byte b))
        {
            color = new RgbaColor(r, g, b);
            return true;
        }

        color = default;
        return false;
    }
}
