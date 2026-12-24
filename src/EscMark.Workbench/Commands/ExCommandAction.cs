namespace EscMark.Workbench.Commands;

/// <summary>
/// Closed union of typed Ex commands parsed from the <c>:</c> command bar.
/// </summary>
internal abstract class ExCommandAction
{
    private ExCommandAction()
    {
    }

    /// <summary>Empty or whitespace-only command line.</summary>
    internal sealed class Empty : ExCommandAction;

    /// <summary>Save the active document (<c>:w</c>, <c>:write</c>).</summary>
    internal sealed class Save : ExCommandAction;

    /// <summary>Close the workbench (<c>:q</c>, <c>:q!</c>).</summary>
    internal sealed class Quit : ExCommandAction
    {
        public required bool Force { get; init; }
    }

    /// <summary>Save and quit (<c>:wq</c>, <c>:x</c>).</summary>
    internal sealed class SaveAndQuit : ExCommandAction;

    /// <summary>Enter the raw Markdown editor (<c>:e</c>, <c>:edit</c>).</summary>
    internal sealed class EnterEditor : ExCommandAction;

    /// <summary>Return to Preview mode (<c>:preview</c>, <c>:p</c>).</summary>
    internal sealed class ExitToPreview : ExCommandAction;

    /// <summary>Unrecognized Ex command text.</summary>
    internal sealed class Unknown : ExCommandAction
    {
        public required string CommandText { get; init; }
    }
}
