namespace EscMark.Workbench.Abstractions.Views.Layout;

/// <summary>
/// Parses user-facing view mode names and aliases into a <see cref="ViewMode"/>.
/// </summary>
public interface IViewModeParser
{
    /// <summary>
    /// Parses a view mode name or alias, defaulting to <see cref="ViewMode.Preview"/> when unrecognized or empty.
    /// </summary>
    /// <param name="value">Raw view mode string from CLI arguments or configuration.</param>
    ViewMode Parse(string? value);
}
