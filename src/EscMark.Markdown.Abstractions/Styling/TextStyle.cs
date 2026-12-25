using System.Runtime.CompilerServices;

namespace EscMark.Markdown.Abstractions.Styling;

/// <summary>
/// Compact 4-byte semantic text style referencing palette slots rather than concrete color values.
/// </summary>
public readonly struct TextStyle : IEquatable<TextStyle>
{
    private const byte NoBackground = byte.MaxValue;

    private readonly byte _foreground;
    private readonly byte _background;
    private readonly TextStyleFlags _flags;

    /// <summary>
    /// Initializes a semantic text style.
    /// </summary>
    /// <param name="Foreground">The foreground color slot.</param>
    /// <param name="Background">Optional background color slot; <see langword="null"/> inherits the surrounding background.</param>
    /// <param name="Flags">Typographic and decoration flags.</param>
    public TextStyle(
        ColorSlot Foreground,
        ColorSlot? Background = null,
        TextStyleFlags Flags = TextStyleFlags.None)
    {
        _foreground = (byte)Foreground;
        _background = Background.HasValue ? (byte)Background.Value : NoBackground;
        _flags = Flags;
    }

    private TextStyle(byte foreground, byte background, TextStyleFlags flags)
    {
        _foreground = foreground;
        _background = background;
        _flags = flags;
    }

    /// <summary>
    /// Default body text style.
    /// </summary>
    public static TextStyle Default => new(ColorSlot.ForegroundPrimary);

    /// <summary>
    /// The foreground color slot.
    /// </summary>
    public ColorSlot Foreground
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (ColorSlot)_foreground;
    }

    /// <summary>
    /// Optional background color slot; <see langword="null"/> inherits the surrounding background.
    /// </summary>
    public ColorSlot? Background
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _background == NoBackground ? null : (ColorSlot)_background;
    }

    /// <summary>
    /// Typographic and decoration flags.
    /// </summary>
    public TextStyleFlags Flags
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _flags;
    }

    /// <summary>
    /// Returns a copy with additional <paramref name="flags"/> combined.
    /// </summary>
    /// <param name="flags">Additional decoration flags to combine with the current flags.</param>
    /// <returns>The updated text style.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public TextStyle WithFlags(TextStyleFlags flags) => new(_foreground, _background, _flags | flags);

    /// <summary>
    /// Returns a copy with a replacement foreground slot.
    /// </summary>
    /// <param name="foreground">The replacement foreground color slot.</param>
    /// <returns>The updated text style.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public TextStyle WithForeground(ColorSlot foreground) => new((byte)foreground, _background, _flags);

    /// <summary>
    /// Returns a copy with a replacement background slot.
    /// </summary>
    /// <param name="background">The replacement background color slot.</param>
    /// <returns>The updated text style.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public TextStyle WithBackground(ColorSlot background) => new(_foreground, (byte)background, _flags);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Equals(TextStyle other)
        => _foreground == other._foreground && _background == other._background && _flags == other._flags;

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is TextStyle other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => _foreground | (_background << 8) | ((int)_flags << 16);

    /// <summary>Determines whether two text styles are equal.</summary>
    public static bool operator ==(TextStyle left, TextStyle right) => left.Equals(right);

    /// <summary>Determines whether two text styles differ.</summary>
    public static bool operator !=(TextStyle left, TextStyle right) => !left.Equals(right);
}
