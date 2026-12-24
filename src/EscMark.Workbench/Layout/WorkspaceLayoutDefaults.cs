namespace EscMark.Workbench.Layout;

/// <summary>
/// Layout spacing constants shared across workspace pane computation.
/// </summary>
internal static class WorkspaceLayoutDefaults
{
    /// <summary>Outer and inter-pane gap in <see cref="Abstractions.Settings.UiStyle.Islands"/> mode.</summary>
    public const int IslandGapPx = 8;

    /// <summary>Outer and inter-pane gap in <see cref="Abstractions.Settings.UiStyle.ClassicTui"/> mode.</summary>
    public const int ClassicGapPx = 4;

    /// <summary>Horizontal gap between the line-number gutter divider and editable or rendered text.</summary>
    public const int GutterTextGapPx = 12;
}
