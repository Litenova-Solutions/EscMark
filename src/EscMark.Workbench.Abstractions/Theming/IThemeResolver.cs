namespace EscMark.Workbench.Abstractions.Theming;

/// <summary>
/// Resolves built-in palettes and external theme definition files into <see cref="ColorPalette"/> instances.
/// </summary>
public interface IThemeResolver
{
    /// <summary>
    /// Resolves a built-in palette by typed identifier.
    /// </summary>
    /// <param name="id">Typed theme identifier.</param>
    ColorPalette Resolve(ThemeId id);

    /// <summary>
    /// Resolves a built-in palette by name or alias, or loads an external theme file.
    /// </summary>
    /// <param name="nameOrPath">Theme name, alias, or filesystem path.</param>
    ColorPalette Resolve(string? nameOrPath);
}
