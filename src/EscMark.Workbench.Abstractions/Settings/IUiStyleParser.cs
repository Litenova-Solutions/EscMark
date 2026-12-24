namespace EscMark.Workbench.Abstractions.Settings;

/// <summary>
/// Parses user-facing UI style strings into <see cref="UiStyle"/> values.
/// </summary>
public interface IUiStyleParser
{
    /// <summary>
    /// Parses a UI style name or alias into a <see cref="UiStyle"/>, defaulting to <see cref="UiStyle.Flat"/>.
    /// </summary>
    /// <param name="value">Raw style string from CLI arguments or configuration.</param>
    UiStyle Parse(string? value);
}
