namespace EscMark.Workbench.Abstractions.Theming;

/// <summary>
/// Reads an external theme definition file into a semantic <see cref="ColorPalette"/>.
/// </summary>
public interface IThemeReader
{
    /// <summary>
    /// Attempts to load a <see cref="ColorPalette"/> from <paramref name="filePath"/>.
    /// </summary>
    /// <param name="filePath">Path to the external theme file.</param>
    /// <returns>The loaded palette, or <see langword="null"/> if the file is missing or invalid.</returns>
    ColorPalette? LoadFromFile(string filePath);
}
