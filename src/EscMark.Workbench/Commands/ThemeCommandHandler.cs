using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Theming;

namespace EscMark.Workbench.Commands;

/// <summary>Handles UI surface style and color palette commands.</summary>
internal sealed class ThemeCommandHandler : ICommandHandler
{
    private readonly Workbench _workbench;

    public ThemeCommandHandler(Workbench workbench)
    {
        ArgumentNullException.ThrowIfNull(workbench);
        _workbench = workbench;
    }

    public Type CommandCategory => typeof(ThemeCommand);

    public void Handle(WorkbenchCommand command)
    {
        switch (command)
        {
            case ThemeCommand.SetStyle setStyle:
                _workbench.Appearance.SetStyle(setStyle.Style);
                _workbench.RewrapAndRebuildLayout();
                _workbench.EmitPersistSettings();
                _workbench.SetStatus($"Style: {setStyle.Style}");
                break;

            case ThemeCommand.SelectBuiltInTheme selectTheme:
                ColorPalette selected = _workbench.Appearance.SelectBuiltInTheme(selectTheme.Theme);
                _workbench.EmitPersistSettings();
                _workbench.SetStatus($"Theme: {selected.Name}");
                break;

            case ThemeCommand.ToggleDarkLight:
                ColorPalette toggled = _workbench.Appearance.ToggleDarkLight();
                _workbench.EmitPersistSettings();
                _workbench.SetStatus($"Theme: {toggled.Name}");
                break;

            case ThemeCommand.CycleTheme:
                ColorPalette cycled = _workbench.Appearance.CycleTheme();
                _workbench.EmitPersistSettings();
                _workbench.SetStatus($"Theme: {cycled.Name}");
                break;

            case ThemeCommand.ToggleAppearancePopup:
                _workbench.Chrome.SetAppearancePopupOpen(!_workbench.Chrome.IsAppearancePopupOpen);
                _workbench.RefreshChrome();
                _workbench.IsRepaintRequired = true;
                break;
        }
    }
}
