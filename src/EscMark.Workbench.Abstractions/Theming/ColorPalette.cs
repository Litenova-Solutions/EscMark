using EscMark.Markdown.Abstractions.Styling;

namespace EscMark.Workbench.Abstractions.Theming;

/// <summary>
/// Pure semantic color palette mapping every <see cref="ColorSlot"/> to a concrete <see cref="RgbaColor"/>.
/// </summary>
public sealed class ColorPalette
{
    private readonly RgbaColor[] _slots;

    /// <summary>
    /// Creates a palette with the given name and slot colors indexed by <see cref="ColorSlot"/>.
    /// </summary>
    /// <param name="name">Display name of the palette.</param>
    /// <param name="slots">Exactly <see cref="SlotCount"/> RGBA colors ordered by <see cref="ColorSlot"/>.</param>
    /// <param name="isLight">Optional explicit light-theme flag; inferred from background luminance when omitted.</param>
    /// <param name="pairedThemeName">Optional counterpart theme name within the same dark/light family.</param>
    /// <param name="id">Optional typed palette identity.</param>
    /// <param name="pairedBuiltInTheme">Optional built-in counterpart theme identifier.</param>
    public ColorPalette(
        string name,
        IReadOnlyList<RgbaColor> slots,
        bool? isLight = null,
        string? pairedThemeName = null,
        ThemeId? id = null,
        BuiltInTheme? pairedBuiltInTheme = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(slots);
        if (slots.Count != SlotCount)
        {
            throw new ArgumentException($"A palette requires exactly {SlotCount} color slots.", nameof(slots));
        }

        Name = name;
        Id = id ?? new ThemeId.ExternalFile { FilePath = name };
        _slots = new RgbaColor[SlotCount];
        for (int i = 0; i < SlotCount; i++)
        {
            _slots[i] = slots[i];
        }

        RgbaColor bg = _slots[(int)ColorSlot.Background];
        IsLight = isLight ?? (((bg.Red * 299) + (bg.Green * 587) + (bg.Blue * 114)) >= 128_000);
        PairedBuiltInTheme = pairedBuiltInTheme;
        PairedThemeName = pairedThemeName;
    }

    /// <summary>Number of semantic color slots in a palette.</summary>
    public const int SlotCount = 20;

    /// <summary>Typed identity of this palette (built-in or external file).</summary>
    public ThemeId Id { get; }

    /// <summary>Display name of the palette.</summary>
    public string Name { get; }

    /// <summary>Whether this palette has a light background.</summary>
    public bool IsLight { get; }

    /// <summary>Optional built-in counterpart theme (dark and light pair) within the same family.</summary>
    public BuiltInTheme? PairedBuiltInTheme { get; }

    /// <summary>Optional counterpart theme name (dark and light pair) within the same family.</summary>
    public string? PairedThemeName { get; }

    /// <summary>Resolves the concrete color assigned to <paramref name="slot"/>.</summary>
    /// <param name="slot">Semantic color slot to read.</param>
    public RgbaColor this[ColorSlot slot] => _slots[(int)slot];

    /// <summary>Lifted surface color for inline pills, active lines, dropdowns, and modals.</summary>
    public RgbaColor SurfaceBackground => _slots[(int)ColorSlot.Surface];

    /// <summary>Translucent selection fill color for mouse text selection across syntax-colored text.</summary>
    public RgbaColor TextSelectionTint => _slots[(int)ColorSlot.SelectionBackground].WithAlpha(195);

    /// <summary>Translucent highlight fill color for inactive search matches.</summary>
    public RgbaColor SearchMatchTint => _slots[(int)ColorSlot.AccentYellow].WithAlpha(72);
}
