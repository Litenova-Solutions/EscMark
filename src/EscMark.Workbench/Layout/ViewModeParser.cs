using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Layout;

/// <summary>
/// Parses user-facing view mode names and aliases into a <see cref="ViewMode"/>.
/// </summary>
internal sealed class ViewModeParser : IViewModeParser
{
    /// <summary>
    /// Parses a view mode name or alias, defaulting to <see cref="ViewMode.Preview"/> when unrecognized or empty.
    /// </summary>
    /// <param name="value">Raw view mode string from CLI arguments or configuration.</param>
    public ViewMode Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return ViewMode.Preview;
        }

        string normalized = value.Trim().ToLowerInvariant();
        return normalized switch
        {
            "split" or "split-h" or "horizontal" => ViewMode.SplitHorizontal,
            "split-v" or "vertical" => ViewMode.SplitVertical,
            "editor" or "edit" => ViewMode.Editor,
            _ => ViewMode.Preview,
        };
    }
}
