using System.Collections.Frozen;
using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Commands;

/// <summary>
/// Thin command registry dispatching domain command unions to their dedicated <see cref="ICommandHandler"/>.
/// </summary>
internal sealed class WorkbenchCommandDispatcher
{
    private readonly Workbench _workbench;
    private readonly ExCommandInterpreter _exCommandInterpreter;
    private readonly FrozenDictionary<Type, ICommandHandler> _handlers;

    /// <summary>Creates a dispatcher bound to <paramref name="workbench"/>.</summary>
    public WorkbenchCommandDispatcher(Workbench workbench, ExCommandInterpreter exCommandInterpreter)
    {
        ArgumentNullException.ThrowIfNull(workbench);
        ArgumentNullException.ThrowIfNull(exCommandInterpreter);
        _workbench = workbench;
        _exCommandInterpreter = exCommandInterpreter;

        ICommandHandler[] registered =
        [
            new DocumentCommandHandler(workbench),
            new ViewCommandHandler(workbench),
            new ThemeCommandHandler(workbench),
            new NavigationCommandHandler(workbench),
            new DialogCommandHandler(workbench),
            new WindowCommandHandler(workbench),
        ];
        _handlers = registered.ToFrozenDictionary(static h => h.CommandCategory);
    }

    /// <summary>Executes a semantic workbench command.</summary>
    public void Execute(WorkbenchCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command is not ThemeCommand.ToggleAppearancePopup)
        {
            _workbench.CloseMenusAndPopups();
        }

        if (command is not WorkbenchCommand.None)
        {
            Type? category = command.GetType().BaseType;
            if (category is not null && _handlers.TryGetValue(category, out ICommandHandler? handler))
            {
                handler.Handle(command);
            }
        }

        _workbench.RefreshChrome();
        _workbench.IsRepaintRequired = true;
    }

    /// <summary>Executes a Vim-style Ex command line.</summary>
    public void ExecuteExCommand(string commandLine)
    {
        switch (_exCommandInterpreter.Parse(commandLine))
        {
            case ExCommandAction.Empty:
                break;

            case ExCommandAction.Save:
                _workbench.SaveActiveDocument();
                break;

            case ExCommandAction.Quit quit:
                _workbench.RequestQuit(quit.Force);
                break;

            case ExCommandAction.SaveAndQuit:
                if (_workbench.SaveActiveDocument())
                {
                    _workbench.RequestQuit(force: true);
                }

                break;

            case ExCommandAction.EnterEditor:
                _workbench.EnterEditor(insertMode: true);
                break;

            case ExCommandAction.ExitToPreview:
                _workbench.SetViewMode(ViewMode.Preview, insertMode: false);
                break;

            case ExCommandAction.Unknown unknown:
                _workbench.SetStatus($"Unknown command: :{unknown.CommandText}");
                break;
        }
    }
}
