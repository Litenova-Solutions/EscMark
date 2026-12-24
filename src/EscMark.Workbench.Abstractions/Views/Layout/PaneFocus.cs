namespace EscMark.Workbench.Abstractions.Views.Layout;

/// <summary>
/// Identifies which primary pane currently holds keyboard focus.
/// </summary>
public enum PaneFocus : byte
{
    /// <summary>Left workspace file tree.</summary>
    FileTree = 0,

    /// <summary>Rendered markdown preview pane.</summary>
    Preview = 1,

    /// <summary>Raw markdown editor pane.</summary>
    Editor = 2,
}
