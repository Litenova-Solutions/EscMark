using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Theming;

namespace EscMark.Workbench.Abstractions.Commands;

/// <summary>
/// Closed union of commands changing the active UI chrome style or color palette.
/// </summary>
public abstract class ThemeCommand : WorkbenchCommand
{
    /// <summary>Initializes a theme command.</summary>
    protected ThemeCommand()
    {
    }

    /// <summary>Switch the workbench chrome style.</summary>
    public sealed class SetStyle : ThemeCommand
    {
        /// <summary>Target UI style.</summary>
        public required UiStyle Style { get; init; }
    }

    /// <summary>Switch to a built-in color palette.</summary>
    public sealed class SelectBuiltInTheme : ThemeCommand
    {
        /// <summary>Target built-in theme identifier.</summary>
        public required BuiltInTheme Theme { get; init; }
    }

    /// <summary>Toggle directly between the last-used dark theme and light theme.</summary>
    public sealed class ToggleDarkLight : ThemeCommand;

    /// <summary>Cycle to the next built-in theme.</summary>
    public sealed class CycleTheme : ThemeCommand;

    /// <summary>Toggle the bottom-left Appearance (theme and style) popup menu.</summary>
    public sealed class ToggleAppearancePopup : ThemeCommand;
}
