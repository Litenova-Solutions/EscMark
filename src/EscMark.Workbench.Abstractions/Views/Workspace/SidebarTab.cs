namespace EscMark.Workbench.Abstractions.Views.Workspace;

/// <summary>
/// Active tab displayed in the left sidebar panel.
/// </summary>
public enum SidebarTab : byte
{
    /// <summary>Workspace file tree browser.</summary>
    Files = 0,

    /// <summary>Heading outline for the active document.</summary>
    Outline = 1,
}
