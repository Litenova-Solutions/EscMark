namespace EscMark.Workbench.Abstractions.Views.Layout;

/// <summary>
/// Active interaction mode of the workbench session.
/// </summary>
public enum SessionMode : byte
{
    /// <summary>Browsing the file tree and reading the rendered markdown preview.</summary>
    Browse = 0,

    /// <summary>Vim normal mode inside the raw markdown editor.</summary>
    EditNormal = 1,

    /// <summary>Insert mode inside the raw markdown editor.</summary>
    EditInsert = 2,

    /// <summary>Ex command entry in the bottom status bar (<c>:</c>).</summary>
    Command = 3,

    /// <summary>In-document search entry in the bottom status bar (<c>/</c>).</summary>
    Search = 4,
}
