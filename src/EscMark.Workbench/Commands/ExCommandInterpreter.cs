namespace EscMark.Workbench.Commands;

/// <summary>
/// Parses Vim-style Ex command strings entered from the <c>:</c> command bar into typed actions.
/// </summary>
internal sealed class ExCommandInterpreter
{
    /// <summary>Parses a raw Ex command string.</summary>
    public ExCommandAction Parse(string commandLine)
    {
        ArgumentNullException.ThrowIfNull(commandLine);

        string cmd = commandLine.Trim();
        if (cmd.Length == 0)
        {
            return new ExCommandAction.Empty();
        }

        return cmd switch
        {
            "w" or "write" => new ExCommandAction.Save(),
            "q" or "quit" => new ExCommandAction.Quit { Force = false },
            "q!" or "quit!" => new ExCommandAction.Quit { Force = true },
            "wq" or "x" => new ExCommandAction.SaveAndQuit(),
            "e" or "edit" => new ExCommandAction.EnterEditor(),
            "preview" or "p" => new ExCommandAction.ExitToPreview(),
            _ => new ExCommandAction.Unknown { CommandText = cmd },
        };
    }
}
