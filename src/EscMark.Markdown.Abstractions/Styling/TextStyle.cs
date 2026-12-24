namespace EscMark.Markdown.Abstractions.Styling;

/// <summary>
/// Semantic text style referencing palette slots rather than concrete color values.
/// </summary>
/// <param name="Foreground">The foreground color slot.</param>
/// <param name="Background">Optional background color slot; <see langword="null"/> inherits the surrounding background.</param>
/// <param name="Flags">Typographic and decoration flags.</param>
public readonly record struct TextStyle(
    ColorSlot Foreground,
    ColorSlot? Background = null,
    TextStyleFlags Flags = TextStyleFlags.None)
{
    /// <summary>
    /// Default body text style.
    /// </summary>
    public static TextStyle Default => new(ColorSlot.ForegroundPrimary);

    /// <summary>
    /// Returns a copy with additional <paramref name="flags"/> combined.
    /// </summary>
    /// <param name="flags">Additional decoration flags to combine with the current flags.</param>
    /// <returns>The updated text style.</returns>
    public TextStyle WithFlags(TextStyleFlags flags) => this with { Flags = Flags | flags };

    /// <summary>
    /// Returns a copy with a replacement foreground slot.
    /// </summary>
    /// <param name="foreground">The replacement foreground color slot.</param>
    /// <returns>The updated text style.</returns>
    public TextStyle WithForeground(ColorSlot foreground) => this with { Foreground = foreground };

    /// <summary>
    /// Returns a copy with a replacement background slot.
    /// </summary>
    /// <param name="background">The replacement background color slot.</param>
    /// <returns>The updated text style.</returns>
    public TextStyle WithBackground(ColorSlot background) => this with { Background = background };
}
