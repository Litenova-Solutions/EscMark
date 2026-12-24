using EscMark.Workbench.Abstractions.Theming;

namespace EscMark.Workbench.Theming;

/// <summary>
/// Cohesive entity owning the active theme palette (cached for O(1) <see cref="IsLightTheme"/> reads)
/// and dark/light theme toggle history.
/// </summary>
internal sealed class ThemePreference
{
    private readonly IThemeResolver _themeResolver;
    private ColorPalette _activePalette;

    /// <summary>Initializes theme preference state and resolves the initial palette once.</summary>
    public ThemePreference(
        IThemeResolver themeResolver,
        string? initialThemeName,
        string? lastDarkThemeName,
        string? lastLightThemeName)
    {
        ArgumentNullException.ThrowIfNull(themeResolver);
        _themeResolver = themeResolver;
        _activePalette = themeResolver.Resolve(initialThemeName);
        LastDarkThemeName = string.IsNullOrWhiteSpace(lastDarkThemeName)
            ? BuiltInPalettes.JetBrainsRiderDark.Name
            : lastDarkThemeName;
        LastLightThemeName = string.IsNullOrWhiteSpace(lastLightThemeName)
            ? BuiltInPalettes.JetBrainsRiderLight.Name
            : lastLightThemeName;
        RecordHistory(_activePalette);
    }

    /// <summary>Active resolved color palette.</summary>
    public ColorPalette Palette => _activePalette;

    /// <summary>Typed identity of the active palette.</summary>
    public ThemeId ActiveThemeId => _activePalette.Id;

    /// <summary>Display name of the active palette.</summary>
    public string ActiveThemeName => _activePalette.Name;

    /// <summary>Whether the active palette has a light background, read in O(1) from the cached palette.</summary>
    public bool IsLightTheme => _activePalette.IsLight;

    /// <summary>Most recently active dark theme name.</summary>
    public string LastDarkThemeName { get; private set; }

    /// <summary>Most recently active light theme name.</summary>
    public string LastLightThemeName { get; private set; }

    /// <summary>Activates <paramref name="palette"/> and updates dark/light toggle history.</summary>
    public ColorPalette Select(ColorPalette palette)
    {
        ArgumentNullException.ThrowIfNull(palette);
        _activePalette = palette;
        RecordHistory(palette);
        return palette;
    }

    /// <summary>Activates a built-in palette by identifier.</summary>
    public ColorPalette SelectBuiltIn(BuiltInTheme theme) => Select(BuiltInPalettes.FromBuiltIn(theme));

    /// <summary>Toggles between dark and light palettes, preferring the active theme's paired counterpart.</summary>
    public ColorPalette ToggleDarkLight()
    {
        ColorPalette target;
        if (_activePalette.PairedBuiltInTheme is { } pairedBuiltIn)
        {
            target = BuiltInPalettes.FromBuiltIn(pairedBuiltIn);
        }
        else if (_activePalette.PairedThemeName is { } pairedName)
        {
            target = _themeResolver.Resolve(pairedName);
        }
        else
        {
            target = _themeResolver.Resolve(_activePalette.IsLight ? LastDarkThemeName : LastLightThemeName);
        }

        return Select(target);
    }

    /// <summary>Cycles through the built-in palettes in order.</summary>
    public ColorPalette CycleBuiltIn()
    {
        BuiltInTheme nextBuiltIn = _activePalette.Id is ThemeId.BuiltIn builtIn
            ? BuiltInPalettes.NextBuiltIn(builtIn.Theme)
            : BuiltInTheme.JetBrainsRiderDark;
        return SelectBuiltIn(nextBuiltIn);
    }

    private void RecordHistory(ColorPalette palette)
    {
        if (palette.IsLight)
        {
            LastLightThemeName = palette.Name;
        }
        else
        {
            LastDarkThemeName = palette.Name;
        }
    }
}
