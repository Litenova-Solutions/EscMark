namespace EscMark.Workbench.Abstractions.Views.StartPage;

/// <summary>
/// Primary actions available on the Start Page when no workspace or document is open.
/// </summary>
public enum StartPageAction : byte
{
    /// <summary>Open an existing Markdown file through the host file dialog.</summary>
    OpenFile = 0,

    /// <summary>Open a workspace directory through the host folder dialog.</summary>
    OpenFolder = 1,

    /// <summary>Create a new untitled Markdown document buffer.</summary>
    NewUntitled = 2,
}
