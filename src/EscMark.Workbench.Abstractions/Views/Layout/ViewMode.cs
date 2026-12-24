namespace EscMark.Workbench.Abstractions.Views.Layout;

/// <summary>
/// Primary document layout mode controlled from the view switcher, menu bar, or keyboard shortcuts.
/// </summary>
public enum ViewMode : byte
{
    /// <summary>Full-width rendered markdown preview.</summary>
    Preview = 0,

    /// <summary>Raw editor on the left, synchronized live preview on the right.</summary>
    SplitHorizontal = 1,

    /// <summary>Raw editor on top, synchronized live preview on the bottom.</summary>
    SplitVertical = 2,

    /// <summary>Full-width raw markdown editor.</summary>
    Editor = 3,
}
